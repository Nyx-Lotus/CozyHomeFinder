using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace CozyHomeFinder;

/// <summary>
/// Keeps the open plots for one world: a full fetch from PaissaDB's REST API, then live changes from its websocket.
/// Everything here runs off the framework thread; the UI reads <see cref="Snapshot"/>.
/// </summary>
public sealed class PaissaClient : IDisposable
{
    private const string ApiBase = "https://paissadb.zhu.codes";
    private const string WsUrl = "wss://paissadb.zhu.codes/ws";
    private static readonly TimeSpan FullRefreshEvery = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan MinManualRefreshGap = TimeSpan.FromSeconds(30);
    // PaissaDB pings anonymous sockets every 90 s; treat 200 s of silence as a dead connection.
    private static readonly TimeSpan WsSilenceLimit = TimeSpan.FromSeconds(200);

    private readonly HttpClient http;
    private readonly object gate = new();
    private readonly Dictionary<PlotKey, OpenPlot> plots = new();
    private CancellationTokenSource? cts;
    private int worldId;
    private DateTime lastFullFetch = DateTime.MinValue;
    private IReadOnlyList<OpenPlot> snapshot = Array.Empty<OpenPlot>();

    public PaissaClient()
    {
        http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("CozyHomeFinder/0.1 (Dalamud plugin; github.com/Nyx-Lotus/CozyHomeFinder)");
    }

    public int WorldId => worldId;
    public string WorldName { get; private set; } = "";
    public string Status { get; private set; } = "Not started";
    public bool Live { get; private set; }
    public DateTime? LastFetchLocal { get; private set; }
    public string? LastError { get; private set; }
    /// <summary>Bumped whenever the plot set changes, so the UI knows to re-filter.</summary>
    public int Version { get; private set; }

    public IReadOnlyList<OpenPlot> Snapshot
    {
        get { lock (gate) return snapshot; }
    }

    /// <summary>Starts (or restarts) tracking a world. Passing 0 stops tracking.</summary>
    public void SetWorld(int newWorldId, string newWorldName)
    {
        if (newWorldId == worldId && cts != null) return;
        Stop();
        worldId = newWorldId;
        WorldName = newWorldName;
        lock (gate)
        {
            plots.Clear();
            Publish();
        }
        if (newWorldId == 0)
        {
            Status = "Log in to load your home world's plots";
            return;
        }
        cts = new CancellationTokenSource();
        var token = cts.Token;
        _ = Task.Run(() => RunAsync(newWorldId, token), token);
    }

    public bool CanRefresh => DateTime.UtcNow - lastFullFetch > MinManualRefreshGap;

    public void RequestRefresh()
    {
        if (worldId == 0 || !CanRefresh || cts == null) return;
        var token = cts.Token;
        var id = worldId;
        _ = Task.Run(() => FetchWorldAsync(id, token), token);
    }

    /// <summary>One fetch of a world, just for its lottery period (the plot list doesn't have to be open).</summary>
    public async Task<LotteryStatus?> FetchStatusAsync(int id)
    {
        try
        {
            var detail = await http.GetFromJsonAsync<WorldDetail>($"{ApiBase}/worlds/{id}", PaissaJson.Options);
            return detail == null ? null : LotteryStatus.From(detail.Districts.SelectMany(d => d.OpenPlots));
        }
        catch (Exception ex)
        {
            Plugin.Log.Debug(ex, "PaissaDB period fetch failed");
            return null;
        }
    }

    private async Task RunAsync(int id, CancellationToken token)
    {
        await FetchWorldAsync(id, token);
        var backoff = TimeSpan.FromSeconds(5);
        while (!token.IsCancellationRequested)
        {
            try
            {
                await ListenAsync(id, token);
                backoff = TimeSpan.FromSeconds(5);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                Plugin.Log.Debug(ex, "PaissaDB websocket dropped");
            }
            Live = false;
            if (token.IsCancellationRequested) return;
            Status = $"Live updates dropped, reconnecting in {backoff.TotalSeconds:0} s";
            try { await Task.Delay(backoff, token); } catch (OperationCanceledException) { return; }
            backoff = TimeSpan.FromSeconds(Math.Min(backoff.TotalSeconds * 2, 120));
            // Anything could have changed while we were disconnected.
            await FetchWorldAsync(id, token);
        }
    }

    private async Task FetchWorldAsync(int id, CancellationToken token)
    {
        lastFullFetch = DateTime.UtcNow;
        try
        {
            var detail = await http.GetFromJsonAsync<WorldDetail>($"{ApiBase}/worlds/{id}", PaissaJson.Options, token);
            if (detail == null || id != worldId) return;
            lock (gate)
            {
                plots.Clear();
                foreach (var d in detail.Districts)
                    foreach (var p in d.OpenPlots)
                        plots[p.Key] = p;
                Publish();
            }
            LastFetchLocal = DateTime.Now;
            LastError = null;
            if (!Live) Status = "Loaded, connecting live updates";
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            LastError = ex.Message;
            Status = "Couldn't reach PaissaDB";
            Plugin.Log.Warning(ex, "PaissaDB fetch failed");
        }
    }

    private async Task ListenAsync(int id, CancellationToken token)
    {
        using var ws = new ClientWebSocket();
        ws.Options.SetRequestHeader("User-Agent", "CozyHomeFinder/0.1 (Dalamud plugin; github.com/Nyx-Lotus/CozyHomeFinder)");
        await ws.ConnectAsync(new Uri(WsUrl), token);
        Live = true;
        Status = "Live";
        var buffer = new byte[16 * 1024];
        var message = new MemoryStream();
        while (ws.State == WebSocketState.Open && !token.IsCancellationRequested)
        {
            if (DateTime.UtcNow - lastFullFetch > FullRefreshEvery)
                await FetchWorldAsync(id, token);

            message.SetLength(0);
            WebSocketReceiveResult result;
            using var silence = CancellationTokenSource.CreateLinkedTokenSource(token);
            silence.CancelAfter(WsSilenceLimit);
            do
            {
                try
                {
                    result = await ws.ReceiveAsync(buffer, silence.Token);
                }
                catch (OperationCanceledException) when (!token.IsCancellationRequested)
                {
                    throw new TimeoutException("No ping from PaissaDB for over 200 s");
                }
                if (result.MessageType == WebSocketMessageType.Close)
                    throw new WebSocketException($"Closed by PaissaDB ({result.CloseStatus} {result.CloseStatusDescription})");
                message.Write(buffer, 0, result.Count);
            } while (!result.EndOfMessage);

            Handle(id, Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length));
        }
    }

    private void Handle(int id, string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var type = root.TryGetProperty("type", out var t) ? t.GetString() : null;
            if (type is null or "ping" || !root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
                return;
            if (!data.TryGetProperty("world_id", out var w) || w.GetInt32() != id)
                return;

            switch (type)
            {
                case "plot_open":
                case "plot_update":
                {
                    var plot = data.Deserialize<OpenPlot>(PaissaJson.Options);
                    if (plot == null) return;
                    lock (gate)
                    {
                        // An update carries no open-time estimate; keep what the open event or the fetch gave us.
                        if (type == "plot_update" && plots.TryGetValue(plot.Key, out var old))
                        {
                            plot.EstTimeOpenMin = old.EstTimeOpenMin;
                            plot.EstTimeOpenMax = old.EstTimeOpenMax;
                        }
                        plots[plot.Key] = plot;
                        Publish();
                    }
                    break;
                }
                case "plot_sold":
                {
                    var sold = data.Deserialize<PlotSold>(PaissaJson.Options);
                    if (sold == null) return;
                    lock (gate)
                    {
                        if (plots.Remove(new PlotKey(sold.DistrictId, sold.WardNumber, sold.PlotNumber)))
                            Publish();
                    }
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.Debug(ex, $"Couldn't read PaissaDB message: {json}");
        }
    }

    // Callers hold the lock.
    private void Publish()
    {
        snapshot = plots.Values.ToArray();
        Version++;
    }

    private void Stop()
    {
        cts?.Cancel();
        cts?.Dispose();
        cts = null;
        Live = false;
    }

    public void Dispose()
    {
        Stop();
        http.Dispose();
    }
}
