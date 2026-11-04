namespace LeavenOps.Api.Shared.Http;

// Defense in depth against CSRF on top of SameSite=Strict cookies:
// state-changing API calls must carry a custom header that a cross-site
// form post cannot set.
public class ClientHeaderMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-LeavenOps-Client";

    public async Task InvokeAsync(HttpContext context)
    {
        var method = context.Request.Method;
        var isSafe = HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method);

        if (!isSafe
            && context.Request.Path.StartsWithSegments("/api")
            && !context.Request.Headers.ContainsKey(HeaderName))
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsJsonAsync(new { error = "missing_client_header" });
            return;
        }

        await next(context);
    }
}
