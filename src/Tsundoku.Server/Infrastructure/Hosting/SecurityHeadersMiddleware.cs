namespace Tsundoku.Server.Infrastructure.Hosting;

/// <summary>
/// Adds the security headers to every response
/// </summary>
public sealed class SecurityHeadersMiddleware
{
    #region Constants

    /// <summary>
    /// Content Security Policy of the application
    /// </summary>
    /// <remarks>
    /// <c>wasm-unsafe-eval</c> is required by the Blazor WebAssembly runtime. <c>form-action</c> is not restricted,
    /// because signing out posts a form whose response redirects to the OpenID Connect provider.
    /// </remarks>
    public const string ContentSecurityPolicy = "default-src 'self'; "
                                                + "script-src 'self' 'wasm-unsafe-eval'; "
                                                + "style-src 'self'; "
                                                + "img-src 'self' data: blob:; "
                                                + "font-src 'self'; "
                                                + "connect-src 'self'; "
                                                + "manifest-src 'self'; "
                                                + "worker-src 'self'; "
                                                + "media-src 'self' blob:; "
                                                + "object-src 'none'; "
                                                + "base-uri 'self'; "
                                                + "frame-ancestors 'none'";

    /// <summary>
    /// Permissions Policy of the application; the camera is required by the barcode scanner
    /// </summary>
    public const string PermissionsPolicy = "camera=(self), microphone=(), geolocation=(), payment=(), usb=()";

    /// <summary>
    /// Referrer Policy of the application
    /// </summary>
    public const string ReferrerPolicy = "strict-origin-when-cross-origin";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Next middleware of the pipeline
    /// </summary>
    private readonly RequestDelegate _next;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="SecurityHeadersMiddleware"/> class
    /// </summary>
    /// <param name="next">Next middleware of the pipeline</param>
    public SecurityHeadersMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Registers the headers and invokes the next middleware
    /// </summary>
    /// <param name="context">Context of the request</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(AddHeaders, context);

        return _next(context);
    }

    /// <summary>
    /// Adds the headers to the response
    /// </summary>
    /// <param name="state">Context of the request</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private static Task AddHeaders(object state)
    {
        var headers = ((HttpContext)state).Response.Headers;

        headers.ContentSecurityPolicy = ContentSecurityPolicy;
        headers.XFrameOptions = "DENY";
        headers.XContentTypeOptions = "nosniff";
        headers["Referrer-Policy"] = ReferrerPolicy;
        headers["Permissions-Policy"] = PermissionsPolicy;

        return Task.CompletedTask;
    }

    #endregion // Methods
}