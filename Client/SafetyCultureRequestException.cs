using System.Net;

namespace SafetyCulture.Client;

/// <summary>
/// A SafetyCulture call that did not succeed: a status outside 2xx, a transport failure (status 0) or a
/// body that could not be read. <see cref="ResponseBody"/> is what SafetyCulture sent back, untrimmed, so
/// the caller decides how much of it to log.
/// </summary>
public sealed class SafetyCultureRequestException(
    string message,
    HttpStatusCode statusCode,
    string? responseBody,
    Exception? innerException = null)
    : Exception(message, innerException)
{
    public HttpStatusCode StatusCode { get; } = statusCode;

    public string? ResponseBody { get; } = responseBody;
}
