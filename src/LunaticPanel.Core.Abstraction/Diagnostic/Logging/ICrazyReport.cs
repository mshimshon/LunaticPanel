using System.Runtime.CompilerServices;

namespace LunaticPanel.Core.Utils.Abstraction.Logging;


public interface ICrazyReport
{
    const string RESET = "\u001b[0m";
    const string DARK_GREEN = "\u001b[32m";
    const string RED = "\u001b[31m";
    const string DARK_CYAN = "\u001b[36m";
    const string DARK_YELLOW = "\u001b[33m";
    void SetModule(string moduleName);
    void SetModule<TClass>(string moduleName) where TClass : class;
    void SetClass<TClass>() where TClass : class;

    void Report(string line, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown");
    void ReportException(string line, Exception ex, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown");
    void ReportError(string line, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown");
    void ReportErrorException(string line, Exception ex, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown");
    void ReportWarning(string line, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown");
    void ReportWarningException(string line, Exception ex, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown");
    void ReportInfo(string line, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown");
    void ReportInfoException(string line, Exception ex, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown");

    void ReportSuccess(string line, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown");
}

public interface ICrazyReport<T> : ICrazyReport { }
