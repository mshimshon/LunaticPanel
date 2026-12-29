using LunaticPanel.Core.Utils.Abstraction.Logging;
using NSubstitute;
using System;
using System.Runtime.CompilerServices;

namespace LunaticPanel.PackageManager.Tests.Web.Pulses.Utils;

public class CrazyReportMock<T> : ICrazyReport<T> where T : class
{
    public ICrazyReport<T> Mock { get; } = Substitute.For<ICrazyReport<T>>();

    public void Report(string line, int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
    => Mock.Report(line, lineNo, file, method);
    public void ReportDataBlock(string line, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
        => Mock.ReportDataBlock(line, lineNo, file, method);

    public void ReportError(string line, int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
        => Mock.ReportError(line, lineNo, file, method);
    public void ReportErrorException(string line, Exception ex, int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
        => Mock.ReportErrorException(line, ex, lineNo, file, method);
    public void ReportException(string line, Exception ex, int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
        => Mock.ReportException(line, ex, lineNo, file, method);
    public void ReportInfo(string line, int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
        => Mock.ReportInfo(line, lineNo, file, method);
    public void ReportInfoException(string line, Exception ex, int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
        => Mock.ReportInfoException(line, ex, lineNo, file, method);
    public void ReportSuccess(string line, int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
        => Mock.ReportSuccess(line, lineNo, file, method);
    public void ReportWarning(string line, int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
        => Mock.ReportWarning(line, lineNo, file, method);
    public void ReportWarningException(string line, Exception ex, int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
        => Mock.ReportWarningException(line, ex, lineNo, file, method);
    public void SetClass<TClass>() where TClass : class
        => Mock.SetClass<TClass>();
    public void SetClass(Type type) => Mock.SetClass(type);

    public void SetModule(string moduleName)
        => Mock.SetModule(moduleName);
    public void SetModule<TClass>(string moduleName) where TClass : class
        => Mock.SetModule<TClass>(moduleName);
}
