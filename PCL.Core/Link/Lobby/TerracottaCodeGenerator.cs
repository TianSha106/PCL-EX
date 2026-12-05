using System;

namespace PCL.Core.Link.Lobby;

/// <summary>
/// 生成陶瓦联机（Terracotta）可用的大厅编号。
/// 编号规则：25 位 Base34 字符，前 24 位小端编码为一个整数（端口取该整数对 65536 取模），
/// 第 25 位为前 24 位各位数字和的模 34 校验位，展示时按 5 位一组用 - 分隔。
/// </summary>
public static class TerracottaCodeGenerator
{
    private const string BaseChars = "0123456789ABCDEFGHJKLMNPQRSTUVWXYZ";

    /// <summary>
    /// 生成一个端口为 <paramref name="port"/> 的陶瓦大厅编号。
    /// </summary>
    /// <param name="port">目标游戏端口，需不小于 100。</param>
    /// <param name="code">带连字符的大厅编号。</param>
    /// <param name="networkName">EasyTier 网络名（编号前 15 位小写）。</param>
    /// <param name="networkSecret">EasyTier 网络密钥（编号第 16~24 位小写）。</param>
    /// <param name="maxAttempts">最大尝试次数。</param>
    public static bool TryGenerate(int port, out string code, out string networkName, out string networkSecret,
        int maxAttempts = 4_000_000)
    {
        code = string.Empty;
        networkName = string.Empty;
        networkSecret = string.Empty;

        if (port is < 100 or > 65535)
            return false;

        // 34^i mod 65536，i = 0..15（第 15 位的权重是 32768）
        var weights = new int[16];
        var power = 1;
        for (var i = 0; i < 16; i++)
        {
            weights[i] = power;
            power = power * 34 % 65536;
        }

        var random = new Random();
        var digits = new byte[24];

        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            var sum = 0;
            for (var i = 0; i < 15; i++)
            {
                var digit = (byte)random.Next(34);
                digits[i] = digit;
                sum = (sum + digit * weights[i]) % 65536;
            }

            int digit15;
            if (sum == port)
                digit15 = 0;
            else if ((sum + 32768) % 65536 == port)
                digit15 = 1;
            else
                continue;

            digits[15] = (byte)digit15;
            for (var i = 16; i < 24; i++)
                digits[i] = (byte)random.Next(34);

            var check = 0;
            for (var i = 0; i < 24; i++)
                check = (digits[i] + check) % 34;

            var chars = new char[25];
            for (var i = 0; i < 24; i++)
                chars[i] = BaseChars[digits[i]];
            chars[24] = BaseChars[check];

            var raw = new string(chars);
            code = $"{raw[..5]}-{raw[5..10]}-{raw[10..15]}-{raw[15..20]}-{raw[20..]}";
            networkName = raw[..15].ToLowerInvariant();
            networkSecret = raw[15..25].ToLowerInvariant();
            return true;
        }

        return false;
    }
}
