using Microsoft.Extensions.Logging;

namespace InterviewCoach.Api.Networking;

public static class ClientIpResolver
{
    private const string CfConnectingIpHeader = "CF-Connecting-IP";

    public static string Resolve(HttpContext ctx, bool trustCfConnectingIp, ILogger logger)
    {
        if (trustCfConnectingIp)
        {
            var value = ctx.Request.Headers[CfConnectingIpHeader].ToString();
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }

            logger.LogWarning(
                "{Header} header is missing while ForwardedHeaders:TrustCfConnectingIp is true; using the remote address.",
                CfConnectingIpHeader);
        }

        return ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }
}
