using System;

namespace HttpClient.Exceptions;

public class HttpClientException : Exception
{
    public HttpClientException(string message) : base(message)
    {
    }

    public HttpClientException(string message, Exception inner) : base(message, inner)
    {
    }
}