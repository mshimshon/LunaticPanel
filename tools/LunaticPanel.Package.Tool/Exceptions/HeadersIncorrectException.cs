using LunaticPanel.Core.Abstraction.Exceptions;

namespace LunaticPanel.Package.Tool.Exceptions;

public class HeadersIncorrectException : HostCodedException
{
    public HeadersIncorrectException() :
        base(nameof(HeadersIncorrectException), "--headers \"key:value;key:value\" is correct format.")
    {
    }
}
