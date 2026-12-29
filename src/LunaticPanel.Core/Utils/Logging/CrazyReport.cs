using LunaticPanel.Core.Abstraction.Extensions;
using LunaticPanel.Core.Utils.Abstraction.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualBasic;
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using static LunaticPanel.Core.Utils.Abstraction.Logging.ICrazyReport;
namespace LunaticPanel.Core.Utils.Logging;

internal class CrazyReport<TClass> : CrazyReport, ICrazyReport<TClass> where TClass : class
{
    public CrazyReport(IServiceProvider serviceProvider) : base(serviceProvider)
    {
        SetClass<TClass>();
    }
}

internal class CrazyReport : ICrazyReport
{
    private string? _moduleName = "System";
    private readonly IServiceProvider _serviceProvider;
    private ILogger? _logger;
    private Guid _circuitId;

    public CrazyReport(IServiceProvider serviceProvider)
    {
        ICrazyReportCircuit? crazyReportCircuit = serviceProvider.GetService<ICrazyReportCircuit>();
        _serviceProvider = serviceProvider;
        _circuitId = crazyReportCircuit?.CircuitId ?? Guid.Empty;
    }

    private void ErrorCatch(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            ReportErrorException($"CRAZY REPORT INTERNAL ERROR: {ex.Message}", ex);
        }
    }

    public void ReportDataBlock(string line, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
    {
        ErrorCatch(() =>
        {
            Console.WriteLine($"[{_circuitId}]{CrazyReportConsole.Prefix(CrazyReportLevel.Reports, lineNo, file, method)}".Magenta());
            Console.WriteLine($"[BEGIN_DATA]".Magenta());
            Console.WriteLine($"{line}".Cyan());
            Console.WriteLine($"[END_DATA]".Magenta());
            Log(line, LogLevel.Trace);
        });
    }
    public void Report(string line, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
    {
        ErrorCatch(() =>
        {
            Console.WriteLine($"[{_circuitId}]{CrazyReportConsole.Prefix(CrazyReportLevel.Reports, lineNo, file, method)}{line}".White());
            Log(line, LogLevel.Trace);
        });
    }
    public void ReportError(string line, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
    {
        ErrorCatch(() =>
        {
            Console.Error.WriteLine($"[{_circuitId}]{CrazyReportConsole.Prefix(CrazyReportLevel.Errors, lineNo, file, method)}{line}".Red());
            Log(line, LogLevel.Error);
        });
    }
    public void ReportInfo(string line, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
    {
        ErrorCatch(() =>
        {
            Console.WriteLine($"{CrazyReportConsole.Prefix(CrazyReportLevel.Reports, lineNo, file, method)}{line}");
            Log(line, LogLevel.Information);
        });
    }
    public void ReportSuccess(string line, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
    {
        ErrorCatch(() =>
        {
            Console.WriteLine($"[{_circuitId}]{CrazyReportConsole.Prefix(CrazyReportLevel.Success, lineNo, file, method)}{line}".Green());
            Log(line, LogLevel.Debug);
        });
    }

    public void ReportWarning(string line, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
    {
        ErrorCatch(() =>
        {
            Console.Error.WriteLine($"[{_circuitId}]::{CrazyReportConsole.Prefix(CrazyReportLevel.Warnings, lineNo, file, method)}{line}".Yellow());
            Log(line, LogLevel.Warning);
        });
    }

    public void SetModule(string moduleName) => _moduleName = moduleName;
    public void SetModule<TClass>(string moduleName) where TClass : class
    {
        SetModule(moduleName);
        SetClass<TClass>();
    }

    public void SetClass<TClass>()
        where TClass : class
    {
        _logger = _serviceProvider.GetService<ILogger<TClass>>();
    }
    private ConcurrentDictionary<Type, Type> _cachedClasse = new();
    public void SetClass(Type type)
    {
        if (_cachedClasse.TryGetValue(type, out Type? genericType))
            _logger = _serviceProvider.GetService(genericType) as ILogger;
        else
        {
            genericType = typeof(ILogger<>).MakeGenericType(type);
            _cachedClasse.TryAdd(type, genericType);
            _logger = _serviceProvider.GetService(genericType) as ILogger;
        }
    }

    private void HandleException(Exception ex, LogLevel logLevel, string line, Action<string, int, string, string> toReport, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
    {
        var lineprocess = string.Format("[{1}] Message: {0}", line, ex.GetType().Name);
        toReport(lineprocess, lineNo, file, method);
        Log(ex, logLevel);
    }
    private void Log(string line, LogLevel logLevel)
    {
        _logger?.Log(logLevel, line);
    }

    private void Log(Exception ex, LogLevel logLevel)
    {
        _logger?.Log(logLevel, ex, ex.Message);
    }


    public void ReportException(string line, Exception ex, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
        => HandleException(ex, LogLevel.Information, line, Report, lineNo, file, method);

    public void ReportErrorException(string line, Exception ex, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
        => HandleException(ex, LogLevel.Error, line, ReportError, lineNo, file, method);


    public void ReportWarningException(string line, Exception ex, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
        => HandleException(ex, LogLevel.Warning, line, ReportWarning, lineNo, file, method);


    public void ReportInfoException(string line, Exception ex, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
        => HandleException(ex, LogLevel.Information, line, ReportInfo, lineNo, file, method);
}
