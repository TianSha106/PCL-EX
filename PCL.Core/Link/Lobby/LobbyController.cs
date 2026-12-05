using PCL.Core.App;
using PCL.Core.App.Localization;
using PCL.Core.Link.EasyTier;
using PCL.Core.Link.Scaffolding;
using PCL.Core.Link.Scaffolding.EasyTier;
using PCL.Core.Link.Scaffolding.Client.Models;
using PCL.Core.Link.Scaffolding.Client.Requests;
using PCL.Core.Logging;
using PCL.Core.Utils.Exts;
using PCL.Core.Utils.OS;
using PCL.Core.Utils.Secret;
using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using PCL.Core.IO.Net;
using static PCL.Core.Link.Lobby.LobbyInfoProvider;
using static PCL.Core.Link.Natayark.NatayarkProfileManager;
using LobbyType = PCL.Core.Link.Scaffolding.Client.Models.LobbyType;
using PCL.Core.Link.McPing;
using PCL.Core.IO.Net.Http;

namespace PCL.Core.Link.Lobby;

/// <summary>
/// The controller of lobby that used for creating Scaffolding entity.
/// </summary>
public sealed class LobbyController
{
    /// <summary>
    /// Demonstrate the current lobby is host or joiner.
    /// </summary>
    public bool IsHost = false;

    /// <summary>
    /// Scaffolding client entity.
    /// </summary>
    public ScaffoldingClientEntity? ScfClientEntity;

    /// <summary>
    /// Scaffolding server entity.
    /// </summary>
    public ScaffoldingServerEntity? ScfServerEntity;

    /// <summary>
    /// 陶瓦联机客户端实体。
    /// </summary>
    public TerracottaClientEntity? TerracottaClientEntity;

    /// <summary>
    /// Launch a Scaffolding Client.
    /// </summary>
    /// <param name="username">Join user name.</param>
    /// <param name="code">Lobby share code.</param>
    /// <returns>Created <see cref="ScaffoldingClientEntity"/>.</returns>
    public async Task<ScaffoldingClientEntity?> LaunchClientAsync(string username, string code, CancellationToken ct = default)
    {
        if (!await _SendTelemetryAsync(false).ConfigureAwait(false))
        {
            return null;
        }

        try
        {
            var scfEntity = await ScaffoldingFactory
                .CreateClientAsync(username, code, LobbyType.Scaffolding, ct).ConfigureAwait(false);

            ScfClientEntity = scfEntity;

            await scfEntity.Client.ConnectAsync().ConfigureAwait(false);

            var port = await scfEntity.Client.SendRequestAsync(new GetServerPortRequest()).ConfigureAwait(false);

            var hostname = string.Empty;

            while (scfEntity.Client.PlayerList is null)
            {
                await Task.Delay(800).ConfigureAwait(false);
            }

            foreach (var profile in scfEntity.Client.PlayerList)
            {
                if (profile.Kind == PlayerKind.HOST)
                {
                    hostname = profile.Name;
                    LogWrapper.Debug($"大厅创建者的用户名: {hostname}");
                }
            }

            var localPort = await scfEntity.EasyTier
                .AddPortForwardAsync(scfEntity.HostInfo.Ip, port)
                .ConfigureAwait(false);
            var desc = hostname.IsNullOrWhiteSpace()
                ? string.Empty
                : Lang.Text("Link.Lobby.MotdDesc", hostname);
            var tcpPortForForward = NetworkHelper.NewTcpPort();

            McForward = new TcpForward(IPAddress.Loopback, tcpPortForForward, IPAddress.Loopback, localPort);
            McBroadcast = new BroadcastLocal(Lang.Text("Link.Lobby.MotdFormat", desc), tcpPortForForward);
            McForward.Start();
            McBroadcast.Start();

            return scfEntity;
        }
        catch (ArgumentNullException e)
        {
            LogWrapper.Error(e, "大厅创建者的用户名为空");
        }
        catch (ArgumentException e)
        {
            if (e.Message.Contains("lobby code"))
            {
                LogWrapper.Error(e, "大厅编号无效");
            }
            else if (e.Message.Contains("hostname"))
            {
                LogWrapper.Error(e, "大厅创建者的用户名无效");
            }
            else
            {
                LogWrapper.Error(e, "在加入大厅时出现意外的无效参数");
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception e)
        {
            LogWrapper.Error(e, "在加入大厅时发生意外错误");
        }

        return null;
    }

    /// <summary>
    /// 通过陶瓦联机（Terracotta）加入大厅。
    /// 陶瓦大厅并不存在 Scaffolding 服务器，因此直接通过 EasyTier 组网并向 10.144.144.1 转发端口。
    /// </summary>
    /// <param name="username">加入者的用户名。</param>
    /// <param name="code">陶瓦大厅编号。</param>
    public async Task<TerracottaClientEntity?> LaunchTerracottaClientAsync(string username, string code, CancellationToken ct = default)
    {
        var lobbyInfo = LobbyInfoProvider.ParseCode(code);
        if (lobbyInfo is null)
        {
            throw new ArgumentException("Invalid lobby code.", nameof(code));
        }

        if (lobbyInfo.Type != LobbyInfoProvider.LobbyType.Terracotta)
        {
            throw new ArgumentException("The lobby code is not a terracotta code.", nameof(code));
        }

        EasyTierEntity? etEntity = null;
        try
        {
            var lobby = new PCL.Core.Link.Scaffolding.Client.Models.LobbyInfo(
                lobbyInfo.OriginalCode,
                "terracotta-mc-" + lobbyInfo.NetworkName,
                lobbyInfo.NetworkSecret);

            etEntity = new EasyTierEntity(lobby, 0, 0, false);
            if (etEntity.Launch() != 0)
            {
                throw new InvalidOperationException("Failed to launch EasyTier Core.");
            }

            if (!await etEntity.WaitForPeerAsync(ct).ConfigureAwait(false))
            {
                throw new InvalidOperationException("EasyTier network is not ready.");
            }

            var localPort = await etEntity.AddPortForwardAsync(lobbyInfo.Ip!, lobbyInfo.Port).ConfigureAwait(false);
            var tcpPortForForward = NetworkHelper.NewTcpPort();
            var motd = Lang.Text("Link.Lobby.MotdFormat",
                string.IsNullOrWhiteSpace(username) ? string.Empty : Lang.Text("Link.Lobby.MotdDesc", username));

            McForward = new TcpForward(IPAddress.Loopback, tcpPortForForward, IPAddress.Loopback, localPort);
            McBroadcast = new BroadcastLocal(motd, tcpPortForForward);
            McForward.Start();
            McBroadcast.Start();

            IsHost = false;
            TerracottaClientEntity = new TerracottaClientEntity(etEntity, lobbyInfo);
            LogWrapper.Info("Link", $"已通过陶瓦联机加入大厅 {code}，本地端口 {tcpPortForForward}");
            return TerracottaClientEntity;
        }
        catch
        {
            if (etEntity is not null)
            {
                await etEntity.StopAsync().ConfigureAwait(false);
            }

            throw;
        }
    }

    /// <summary>
    /// 通过陶瓦联机（Terracotta）创建大厅。
    /// 先生成端口与本地游戏端口一致的陶瓦编号，再以主机身份组网；
    /// 其他玩家按编号中的 10.144.144.1:端口 即可连接到本机的游戏端口。
    /// </summary>
    /// <param name="username">主机用户名。</param>
    /// <param name="port">本机 Minecraft 端口（局域网开放端口）。</param>
    public async Task<TerracottaServerEntity?> LaunchTerracottaServerAsync(string username, int port, CancellationToken ct = default)
    {
        if (!TerracottaCodeGenerator.TryGenerate(port, out var code, out var networkName, out var networkSecret))
        {
            throw new InvalidOperationException("Failed to generate a terracotta lobby code for port " + port + ".");
        }

        EasyTierEntity? etEntity = null;
        try
        {
            var lobby = new PCL.Core.Link.Scaffolding.Client.Models.LobbyInfo(code, "terracotta-mc-" + networkName, networkSecret);
            etEntity = new EasyTierEntity(lobby, 0, 0, true);
            if (etEntity.Launch() != 0)
            {
                throw new InvalidOperationException("Failed to launch EasyTier Core.");
            }

            if (!await etEntity.WaitForNetworkAsync(ct).ConfigureAwait(false))
            {
                throw new InvalidOperationException("EasyTier network is not ready.");
            }

            var lobbyInfo = LobbyInfoProvider.ParseCode(code)
                            ?? throw new InvalidOperationException("Failed to parse the generated terracotta lobby code.");

            IsHost = true;
            TerracottaClientEntity = new TerracottaClientEntity(etEntity, lobbyInfo, code);
            LogWrapper.Info("Link", $"已通过陶瓦联机创建大厅 {code}，游戏端口 {port}");
            return new TerracottaServerEntity(etEntity, lobbyInfo, code, username);
        }
        catch
        {
            if (etEntity is not null)
            {
                await etEntity.StopAsync().ConfigureAwait(false);
            }

            throw;
        }
    }

    /// <summary>
    /// Launch a Scaffolding Server.
    /// </summary>
    /// <param name="username">Host user name.</param>
    /// <param name="port">Minecraft port.</param>
    /// <returns>Created <see cref="ScaffoldingServerEntity"/>.</returns>
    /// <remarks>
    /// Because of event handling of Scaffolding Server. You SHOULD start the server on your own.
    /// </remarks>
    public async Task<ScaffoldingServerEntity?> LaunchServerAsync(string username, int port)
    {
        if (!await _SendTelemetryAsync(true).ConfigureAwait(false))
        {
            return null;
        }

        try
        {
            var scfEntity = ScaffoldingFactory.CreateServer(port, username);
            ScfServerEntity = scfEntity;
            IsHost = true;

            LogWrapper.Info("LobbyController", "Successfully to launch Scaffolding Server.");

            return scfEntity;
        }
        catch (Exception e)
        {
            LogWrapper.Error(e, "Occurred error when launching Scafolding Server.");
        }

        return null;
    }

    /// <summary>
    /// 检查主机的 MC 实例是否可用。
    /// </summary>
    public static async Task<bool> IsHostInstanceAvailableAsync(int port)
    {
        using var ping = McPingServiceFactory.CreateService("127.0.0.1", port);
        var info = await ping.PingAsync().ConfigureAwait(false);

        if (info is not null) return true;

        LogWrapper.Warn("Link", $"本地 MC 局域网实例 ({port}) 疑似已关闭");

        return false;
    }

    /// <summary>
    /// 退出大厅。这将同时关闭 EasyTier 和 MC 端口转发，需要自行清理 UI。
    /// </summary>
    public async Task<int> CloseAsync()
    {
        McForward?.Stop();
        McBroadcast?.Stop();
        try
        {
            if (ScfClientEntity is not null)
            {
                await ScfClientEntity.EasyTier.StopAsync().ConfigureAwait(false);
                await ScfClientEntity.Client.DisposeAsync().ConfigureAwait(false);
            }
            else if (ScfServerEntity is not null)
            {
                await ScfServerEntity.EasyTier.StopAsync().ConfigureAwait(false);
                await ScfServerEntity.Server.DisposeAsync().ConfigureAwait(false);
            }
            else if (TerracottaClientEntity is not null)
            {
                await TerracottaClientEntity.EasyTier.StopAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            ScfClientEntity = null;
            ScfServerEntity = null;
            TerracottaClientEntity = null;
        }
        return 0;
    }

    private static async Task<bool> _SendTelemetryAsync(bool isHost)
    {
        LogWrapper.Info("Link", "开始发送联机数据");
        var servers = Config.Link.CustomRelayServer;
        var serverType = Config.Link.ServerType;

        if (Config.Link.ServerType != 2)
        {
            servers = (
                from relay in ETRelay.RelayList
                where (relay.Type == ETRelayType.Selfhosted && serverType != 2) || (relay.Type == ETRelayType.Community && serverType == 1)
                select relay
            ).Aggregate(servers, (current, relay) => current + $"{relay.Url};");
        }

        JsonObject data = new()
        {
            ["Tag"] = "Link",
            ["Id"] = Identify.LauncherId,
            ["CustomName"] = Config.Link.Username,
            ["Servers"] = servers,
            ["IsHost"] = isHost
        };
        JsonObject sendData = new() { ["data"] = data };

        try
        {
            HttpContent httpContent = new StringContent(sendData.ToJsonString(), Encoding.UTF8, "application/json");
            var key = EnvironmentInterop.GetSecret("TelemetryKey");
            if (key is null)
            {
                if (RequiresLogin)
                {
                    LogWrapper.Error("Link", "联机数据发送失败，未设置 TelemetryKey");
                    return false;
                }
                LogWrapper.Warn("Link", "联机数据发送失败，未设置 TelemetryKey，跳过发送");
            }
            else
            {
                using var response = await HttpRequest
                    .CreatePost("https://pcl2ce.pysio.online/post")
                    .WithContent(httpContent)
                    .WithBearerToken(key)
                    .SendAsync()
                    .ConfigureAwait(false);

                if (!response.IsSuccess)
                {
                    if (RequiresLogin)
                    {
                        LogWrapper.Error("Link", "联机数据发送失败，响应内容为空");
                        return false;
                    }
                    LogWrapper.Warn("Link", "联机数据发送失败，响应内容为空，跳过发送");
                }
                else
                {
                    var result = await response.AsStringAsync().ConfigureAwait(false);
                    if (result.Contains("数据已成功保存"))
                    {
                        LogWrapper.Info("Link", "联机数据已发送");
                    }
                    else
                    {
                        if (RequiresLogin)
                        {
                            LogWrapper.Error("Link", "联机数据发送失败，响应内容: " + result);
                            return false;
                        }
                        LogWrapper.Warn("Link", "联机数据发送失败，跳过发送，响应内容: " + result);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            if (RequiresLogin)
            {
                LogWrapper.Error(ex, "Link",
                    ex.Message.Contains("429") ? "联机数据发送失败，请求过于频繁" : "联机数据发送失败");
                return false;
            }
            LogWrapper.Warn(ex, "Link", "联机数据发送失败，跳过发送");
        }

        return true;
    }
}


/// <summary>
/// 陶瓦联机客户端实体。
/// </summary>
/// <param name="EasyTier">EasyTier 实体。</param>
/// <param name="LobbyInfo">已解析的陶瓦大厅信息。</param>
public record TerracottaClientEntity(EasyTierEntity EasyTier, LobbyInfoProvider.LobbyInfo LobbyInfo, string? Code = null);

/// <summary>
/// 陶瓦联机主机实体。
/// </summary>
/// <param name="EasyTier">EasyTier 实体。</param>
/// <param name="LobbyInfo">已解析的陶瓦大厅信息。</param>
/// <param name="Code">分享给其他玩家的大厅编号。</param>
/// <param name="UserName">主机用户名。</param>
public record TerracottaServerEntity(EasyTierEntity EasyTier, LobbyInfoProvider.LobbyInfo LobbyInfo, string Code, string UserName);
