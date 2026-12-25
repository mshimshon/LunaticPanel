using LunaticPanel.Core.Abstraction.Extensions;
using System.Runtime.CompilerServices;

namespace LunaticPanel.Core.Utils.Abstraction.Logging;
/// <summary>
/// Quick Global Coloring Console Logging.<br/>
/// Note: Has limited features and configuration compared to ICrazyReport service but can be useful where services aren't available.
/// Report Info and Report Success = STDOUT anything else STDERR
/// </summary>
public static class CrazyReportConsole
{

    private static readonly Dictionary<string, string> _exactMatches = new(StringComparer.Ordinal)
    {
        [".ctor"] = "Constructor",
        [".cctor"] = "Static Constructor",
        ["Finalize"] = "Destructor / Finalizer",
        ["Invoke"] = "Delegate Invoke",
        ["<Clone>$"] = "Record Clone (with)",
        ["op_Addition"] = "Operator +",
        ["op_Subtraction"] = "Operator -",
        ["op_Multiply"] = "Operator *",
        ["op_Division"] = "Operator /",
        ["op_Equality"] = "Operator ==",
        ["op_Inequality"] = "Operator !=",
        ["op_Implicit"] = "Implicit Cast",
        ["op_Explicit"] = "Explicit Cast",
        ["op_UnaryNegation"] = "Unary Operator -",
        ["op_LogicalNot"] = "Operator !"
    };

    public static CrazyReportLevel[] LogLevel { get; set; } = [
            CrazyReportLevel.Errors,
            CrazyReportLevel.Highlights,
            CrazyReportLevel.Info,
            CrazyReportLevel.Reports,
            CrazyReportLevel.Success,
            CrazyReportLevel.Warnings
        ];
    public static string Prefix(CrazyReportLevel severity, int lineNo, string callerFile, string methodCaller)
    {
        callerFile = Pathf.Normalize(callerFile, 'c');
        string filename = Path.GetFileNameWithoutExtension(callerFile);

        if (_exactMatches.ContainsKey(methodCaller))
            methodCaller = _exactMatches[methodCaller];

        string severityString = "Trace";
        if (severity == CrazyReportLevel.Errors)
            severityString = "ERR";
        else if (severity == CrazyReportLevel.Highlights)
            severityString = "ATT";
        else if (severity == CrazyReportLevel.Info)
            severityString = "INF";
        else if (severity == CrazyReportLevel.Success)
            severityString = "OK";
        else if (severity == CrazyReportLevel.Warnings)
            severityString = "WARN";
        return $"[{severityString}]::[{DateTime.Now}]::[{filename}]::[{methodCaller}]::{lineNo}: ";
    }
    public static void ReportDataBlock(string line, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
    {
        if (LogLevel.Contains(CrazyReportLevel.Reports))
        {
            Console.WriteLine($"{Prefix(CrazyReportLevel.Reports, lineNo, file, method)}".Magenta());
            Console.WriteLine($"[BEGIN_DATA]".Magenta());
            Console.WriteLine($"{line}".Cyan());
            Console.WriteLine($"[END_DATA]".Magenta());
        }
    }
    public static void Report(string line, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
    {
        if (LogLevel.Contains(CrazyReportLevel.Reports))
            Console.WriteLine($"{Prefix(CrazyReportLevel.Reports, lineNo, file, method)}{line}".White());
    }
    public static void ReportError(string line, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
    {
        if (LogLevel.Contains(CrazyReportLevel.Errors))
            Console.Error.WriteLine($"{Prefix(CrazyReportLevel.Errors, lineNo, file, method)}{line}".Red());
    }


    public static void ReportErrorException(string line, Exception ex, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
    {
        if (LogLevel.Contains(CrazyReportLevel.Errors))
        {
            Console.Error.WriteLine($"{Prefix(CrazyReportLevel.Errors, lineNo, file, method)}{ex.Message}".Red());
            Console.Error.WriteLine($"{Prefix(CrazyReportLevel.Errors, lineNo, file, method)}{line}".Red());
        }
    }


    public static void ReportWarning(string line, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
    {
        if (LogLevel.Contains(CrazyReportLevel.Warnings))
            Console.Error.WriteLine($"{Prefix(CrazyReportLevel.Reports, lineNo, file, method)}{line}".Yellow());
    }
    public static void ReportWarningException(string line, Exception ex, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
    {
        if (LogLevel.Contains(CrazyReportLevel.Warnings))
        {
            Console.Error.WriteLine($"{Prefix(CrazyReportLevel.Warnings, lineNo, file, method)}{ex.Message}".Yellow());
            Console.Error.WriteLine($"{Prefix(CrazyReportLevel.Warnings, lineNo, file, method)}{line}".Yellow());
        }
    }
    public static void ReportInfo(string line, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
    {
        if (LogLevel.Contains(CrazyReportLevel.Info))
            Console.WriteLine($"{Prefix(CrazyReportLevel.Info, lineNo, file, method)}{line}".Cyan());
    }
    public static void ReportSuccess(string line, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
    {
        if (LogLevel.Contains(CrazyReportLevel.Success))
            Console.WriteLine($"{Prefix(CrazyReportLevel.Success, lineNo, file, method)}{line}".Green());
    }

    public static void ReportHighlight(string line, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
    {
        if (LogLevel.Contains(CrazyReportLevel.Highlights))
            Console.Error.WriteLine($"{Prefix(CrazyReportLevel.Highlights, lineNo, file, method)}{line}".Magenta());
    }

    public static void SafeReport(this ICrazyReport? crazyReport, string line, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
    {
        if (crazyReport != default)
            crazyReport?.Report(line, lineNo, file, method);
        else Report(line);
    }
    public static void SafeReportException(this ICrazyReport? crazyReport, string line, Exception ex, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
    {
        if (crazyReport != default)
            crazyReport?.ReportException(line, ex, lineNo, file, method);
        else ReportError(line, lineNo, file, method);
    }

    public static void SafeReportError(this ICrazyReport? crazyReport, string line, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
    {
        if (crazyReport != default)
            crazyReport?.ReportError(line, lineNo, file, method);
        else ReportError(line, lineNo, file, method);
    }
    public static void SafeReportErrorException(this ICrazyReport? crazyReport, string line, Exception ex, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
    {
        if (crazyReport != default)
            crazyReport?.ReportErrorException(line, ex, lineNo, file, method);
        else ReportError(line, lineNo, file, method);
    }


    public static void SafeReportWarning(this ICrazyReport? crazyReport, string line, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
    {
        if (crazyReport != default)
            crazyReport?.ReportWarning(line, lineNo, file, method);
        else ReportWarning(line, lineNo, file, method);
    }
    public static void SafeReportWarningException(this ICrazyReport? crazyReport, string line, Exception ex, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
    {
        if (crazyReport != default)
            crazyReport?.ReportWarningException(line, ex, lineNo, file, method);
        else ReportWarning(line, lineNo, file, method);
    }


    public static void SafeReportInfo(this ICrazyReport? crazyReport, string line, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
    {
        if (crazyReport != default)
            crazyReport?.ReportInfo(line, lineNo, file, method);
        else ReportInfo(line, lineNo, file, method);
    }
    public static void SafeReportInfoException(this ICrazyReport? crazyReport, string line, Exception ex, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
    {
        if (crazyReport != default)
            crazyReport?.ReportInfoException(line, ex, lineNo, file, method);
        else ReportInfo(line, lineNo, file, method);
    }

    public static void SafeReportSuccess(this ICrazyReport? crazyReport, string line, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
    {
        if (crazyReport != default)
            crazyReport?.ReportSuccess(line, lineNo, file, method);
        else ReportSuccess(line, lineNo, file, method);
    }

}
