using System.Net;
namespace Prepper;
internal sealed class PrepperApiException(HttpStatusCode statusCode, string message) : Exception(message)
{
    public HttpStatusCode StatusCode { get; } = statusCode;
}
