namespace GameBox.Identity.Shared.Web;

/// <summary>Страницы входа открываются только во всплывающем окне или вкладке, но не во фрейме (защита от кликджекинга).</summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        var h = context.Response.Headers;
        h.ContentSecurityPolicy = "frame-ancestors 'none'";
        h.XFrameOptions = "DENY";
        h.XContentTypeOptions = "nosniff";
        h["Referrer-Policy"] = "strict-origin-when-cross-origin";
        return next(context);
    }
}
