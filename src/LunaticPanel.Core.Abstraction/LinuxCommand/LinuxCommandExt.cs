using LunaticPanel.Core.Abstraction.Exceptions;
using LunaticPanel.Core.Utils.Abstraction.LinuxCommand.Enums;
using LunaticPanel.Core.Utils.Abstraction.LinuxCommand.Exceptions;
using LunaticPanel.Core.Utils.Abstraction.Logging;
using System.Runtime.CompilerServices;
using System.Text;

namespace LunaticPanel.Core.Utils.Abstraction.LinuxCommand;

public static class LinuxCommandExt
{
    /// <summary>
    /// Starts a fluent command-building session for the specified <see cref="ILinuxCommand"/> using the given raw shell command.
    /// </summary>
    /// <param name="linuxCommand">The Linux command executor that will eventually run the built command.</param>
    /// <param name="command">The raw shell command to execute (e.g. <c>"ls -la /tmp"</c>).</param>
    /// <returns>A <see cref="LinuxCommandBuilderContext"/> used to configure and chain further options before execution.</returns>
    public static LinuxCommandBuilderContext BuildCommand(this ILinuxCommand linuxCommand, string command)
        => new()
        {
            CommandBuilder = new LinuxCommandBuilder(command),
            LinuxCommand = linuxCommand,
        };

    /// <summary>
    /// Starts a fluent command-building session for the specified <see cref="ILinuxCommand"/>, wrapping the given shell command inside a template.
    /// </summary>
    /// <param name="linuxCommand">The Linux command executor that will eventually run the built command.</param>
    /// <param name="command">The raw shell command to embed into the wrapper (e.g. <c>"ls -la"</c>).</param>
    /// <param name="wrapper">A format template containing a single <c>{0}</c> placeholder where the padded command is inserted (e.g. <c>"[[{0}]]"</c> or <c>"/bin/sh -c '{0}'"</c>).</param>
    /// <returns>A <see cref="LinuxCommandBuilderContext"/> used to configure and chain further options before execution.</returns>
    // [[{0}]]
    public static LinuxCommandBuilderContext BuildCommand(this ILinuxCommand linuxCommand, string command, string wrapper)
    => new()
    {
        CommandBuilder = new LinuxCommandBuilder(string.Format(wrapper, $"{command}")),
        LinuxCommand = linuxCommand,
    };
    /// <summary>
    /// Starts a fluent command-building session that executes the given script file with <c>/bin/bash</c>.
    /// </summary>
    /// <param name="linuxCommand">The Linux command executor that will eventually run the built command.</param>
    /// <param name="file">The path to the bash script file to execute (e.g. <c>"root/scripts/setup.sh"</c>).</param>
    /// <returns>A <see cref="LinuxCommandBuilderContext"/> used to configure and chain further options before execution.</returns>
    public static LinuxCommandBuilderContext BuildBash(this ILinuxCommand linuxCommand, string file)
        => new()
        {
            CommandBuilder = new LinuxCommandBuilder($"{Path.Combine("/", "bin", "bash")} {file}"),
            LinuxCommand = linuxCommand
        };

    private static IReadOnlyCollection<LinuxSubCommandDescriptor> CreateAndPreserveSubCommands(this LinuxCommandBuilderContext context, LinuxSubCommandDescriptor toAdd)
    {
        if (context.CommandBuilder.SubCommands != default)
            return new List<LinuxSubCommandDescriptor>(context.CommandBuilder.SubCommands) {
                toAdd
            }.AsReadOnly();
        return new List<LinuxSubCommandDescriptor>() {
                toAdd
            }.AsReadOnly();
    }

    private static LinuxCommandBuilderContext AddToSubCommands(this LinuxCommandBuilderContext context, string command, CommandOperand operand)
        => context.UpdateBuilder(p => p with
        {
            SubCommands = context.CreateAndPreserveSubCommands(new LinuxSubCommandDescriptor(command, operand))
        });
    /// <summary>
    /// Appends a sub-command chained with the logical AND operator (<c>&amp;&amp;</c>): this command runs only when the previous command succeeds.
    /// </summary>
    /// <param name="context">The current command builder context.</param>
    /// <param name="command">The shell command to run after a successful previous command.</param>
    /// <returns>The updated <see cref="LinuxCommandBuilderContext"/> with the appended sub-command, for further chaining.</returns>
    public static LinuxCommandBuilderContext AndCommand(this LinuxCommandBuilderContext context, string command)
        => context.AddToSubCommands(command, CommandOperand.And);

    // /bin/sh -c 'payload=$(cat); printf "<<<PAYLOAD_BEGIN>>>%s<<<PAYLOAD_END>>>\n" "$payload"'
    // /bin/sh -c 'payload="$0"; printf "<<<PAYLOAD>>>%s<<<ENDPAYLOAD>>>\n" "$payload"' "$(cat)"
    // ls / && /bin/bash -c '\''payload="$0"; printf "<<<PAYLOAD_BEGIN>>>%s<<<PAYLOAD_BEGIN>>>" "$payload"'\'' '\''{"Completed":false,"failure_message":"hey"}'\'''

    private const string PAYLOAD_BEGIN_SYMBOL = @"<<<PAYLOAD_BEGIN>>>";
    private const string PAYLOAD_END_SYMBOL = @"<<<PAYLOAD_END>>>";

    private static string ToBase64(this string str)
    {
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(str));
    }

    /// <summary>
    /// Wraps the given content between the payload begin/end marker symbols so it can be recognized and extracted from command output.
    /// </summary>
    /// <param name="linuxCommand">The Linux command executor performing the wrapping.</param>
    /// <param name="payload">The raw content to wrap (typically JSON or another serialized result).</param>
    /// <returns>The payload string surrounded by the begin and end marker symbols.</returns>
    public static string WrapContentAsPayload(this ILinuxCommand linuxCommand, string payload)
    {
        string processedPayload = ToBase64(payload); ;
        return $"{PAYLOAD_BEGIN_SYMBOL}{processedPayload}{PAYLOAD_END_SYMBOL}";
    }

    /// <summary>
    /// Wraps the given content between the payload begin/end marker symbols so it can be recognized and extracted from command output.
    /// </summary>
    /// <param name="context">The current command builder context, used to resolve its underlying <see cref="ILinuxCommand"/>.</param>
    /// <param name="payload">The raw content to wrap (typically JSON or another serialized result).</param>
    /// <returns>The payload string surrounded by the begin and end marker symbols.</returns>
    public static string WrapContentAsPayload(this LinuxCommandBuilderContext context, string payload)
        => context.LinuxCommand.WrapContentAsPayload(payload);

    private static string PrintPayload(string payload)
        => $"printf \"{PAYLOAD_BEGIN_SYMBOL}%s{PAYLOAD_END_SYMBOL}\\n\" \"{payload}\"";
    private static string PrintPayloadCommand(string command)
        => $"printf '{PAYLOAD_BEGIN_SYMBOL}'; echo '{command}' | base64 -d | sh; printf '{PAYLOAD_END_SYMBOL}\\n'";
    /// <summary>
    /// Appends an AND-chained sub-command that prints the given payload to standard output between the payload marker symbols.
    /// </summary>
    /// <param name="context">The current command builder context.</param>
    /// <param name="payload">The content to emit as a marked payload (it is Base64-encoded internally before printing).</param>
    /// <returns>The updated <see cref="LinuxCommandBuilderContext"/> with the appended sub-command, for further chaining.</returns>
    public static LinuxCommandBuilderContext AndPrintPayload(this LinuxCommandBuilderContext context, string payload)
        => context.AndCommand(PrintPayload(ToBase64(payload)));
    /// <summary>
    /// Appends an AND-chained sub-command that executes the given shell command and prints its result between the payload marker symbols.
    /// </summary>
    /// <param name="context">The current command builder context.</param>
    /// <param name="command">The shell command to decode, execute via <c>sh</c>, and emit as a marked payload (Base64-encoded internally).</param>
    /// <returns>The updated <see cref="LinuxCommandBuilderContext"/> with the appended sub-command, for further chaining.</returns>
    public static LinuxCommandBuilderContext AndPayloadCommand(this LinuxCommandBuilderContext context, string command)
        => context.AndCommand(PrintPayloadCommand(ToBase64(command)));
    /// <summary>
    /// Appends a sub-command chained with the logical OR operator (<c>||</c>): this command runs only when the previous command fails.
    /// </summary>
    /// <param name="context">The current command builder context.</param>
    /// <param name="command">The shell command to run as a fallback after a failed previous command.</param>
    /// <returns>The updated <see cref="LinuxCommandBuilderContext"/> with the appended sub-command, for further chaining.</returns>
    public static LinuxCommandBuilderContext OrCommand(this LinuxCommandBuilderContext context, string command)
        => context.AddToSubCommands(command, CommandOperand.Or);

    /// <summary>
    /// Appends an OR-chained fallback sub-command that executes the given shell command and prints its result between the payload marker symbols.
    /// </summary>
    /// <param name="context">The current command builder context.</param>
    /// <param name="command">The shell command to decode, execute via <c>sh</c>, and emit as a marked payload when the previous command fails (Base64-encoded internally).</param>
    /// <returns>The updated <see cref="LinuxCommandBuilderContext"/> with the appended sub-command, for further chaining.</returns>
    public static LinuxCommandBuilderContext OrPayloadCommand(this LinuxCommandBuilderContext context, string command)
        => context.OrCommand(PrintPayloadCommand(ToBase64(command)));
    /// <summary>
    /// Appends an OR-chained fallback sub-command that prints the given payload to standard output between the payload marker symbols when the previous command fails.
    /// </summary>
    /// <param name="context">The current command builder context.</param>
    /// <param name="payload">The content to emit as a marked payload (it is Base64-encoded internally before printing).</param>
    /// <returns>The updated <see cref="LinuxCommandBuilderContext"/> with the appended sub-command, for further chaining.</returns>
    public static LinuxCommandBuilderContext OrPrintPayload(this LinuxCommandBuilderContext context, string payload)
        => context.OrCommand(PrintPayload(ToBase64(payload)));
    /// <summary>
    /// Overrides the report used by this command execution with the specified <see cref="ICrazyReport"/> instance.
    /// </summary>
    /// <param name="context">The current command builder context.</param>
    /// <param name="crazyReport">The report implementation that will collect and publish the command's results instead of the default one.</param>
    /// <returns>The updated <see cref="LinuxCommandBuilderContext"/> with the overridden report, for further chaining.</returns>
    public static LinuxCommandBuilderContext SetCrazyReport(this LinuxCommandBuilderContext context, ICrazyReport crazyReport)
    => context.UpdateBuilder(p => p with { CrazyReportOverride = crazyReport });

    /// <summary>
    /// Enables automatic cleaning of the console stream: each incoming line is stripped of ANSI color codes and other polluting characters before being processed.
    /// </summary>
    /// <param name="context">The current command builder context.</param>
    /// <returns>The updated <see cref="LinuxCommandBuilderContext"/> with stream cleaning enabled, for further chaining.</returns>
    public static LinuxCommandBuilderContext AutoCleanConsoleStream(this LinuxCommandBuilderContext context)
        => context.UpdateBuilder(p => p with { AutoCleanConsoleStream = true });
    /// <summary>
    /// Appends a sub-command chained with the standard pipe operator (<c>|</c>): the standard output of the previous command is relayed into the input of this command.
    /// </summary>
    /// <param name="context">The current command builder context.</param>
    /// <param name="command">The shell command that consumes the piped standard output of the previous command.</param>
    /// <returns>The updated <see cref="LinuxCommandBuilderContext"/> with the appended sub-command, for further chaining.</returns>
    public static LinuxCommandBuilderContext PatchInStdPipeCommand(this LinuxCommandBuilderContext context, string command)
        => context.UpdateBuilder(p => p with { PipeFail = true }).AddToSubCommands(command, CommandOperand.PipeIn);
    /// <summary>
    /// Appends a pipe sub-command that takes the standard output of the previous command and re-emits it as a valid marked payload.
    /// </summary>
    /// <param name="context">The current command builder context.</param>
    /// <returns>The updated <see cref="LinuxCommandBuilderContext"/> with the appended pipe sub-command, for further chaining.</returns>
    public static LinuxCommandBuilderContext PatchInStdOutAsPayload(this LinuxCommandBuilderContext context)
    => context.PatchInStdPipeCommand(PrintPayload("$(cat)"));

    /// <summary>
    /// Appends a sub-command chained with the combined pipe operator (<c>|&amp;</c>): both the standard output and the standard error of the previous command are relayed into the input of this command.
    /// </summary>
    /// <param name="context">The current command builder context.</param>
    /// <param name="command">The shell command that consumes the piped stdout and stderr of the previous command.</param>
    /// <returns>The updated <see cref="LinuxCommandBuilderContext"/> with the appended sub-command, for further chaining.</returns>
    public static LinuxCommandBuilderContext PatchInAllPipesCommand(this LinuxCommandBuilderContext context, string command)
        => context.UpdateBuilder(p => p with { PipeFail = true }).AddToSubCommands(command, CommandOperand.PipeAll);


    /// <summary>
    /// Configures the command to run as the specified user.
    /// </summary>
    /// <param name="context">The current command builder context.</param>
    /// <param name="user">The user account under which the command will be executed.</param>
    /// <returns>The updated <see cref="LinuxCommandBuilderContext"/> with the run-as user set, for further chaining.</returns>
    public static LinuxCommandBuilderContext AsUser(this LinuxCommandBuilderContext context, string user)
        => context.UpdateBuilder(p => p with { RunAs = user });
    /// <summary>
    /// Sets the working directory in which the command will be executed.
    /// </summary>
    /// <param name="context">The current command builder context.</param>
    /// <param name="dir">The absolute path of the working directory for the command execution.</param>
    /// <returns>The updated <see cref="LinuxCommandBuilderContext"/> with the working directory set, for further chaining.</returns>
    public static LinuxCommandBuilderContext SetWorkingDir(this LinuxCommandBuilderContext context, string dir)
    => context.UpdateBuilder(p => p with { WorkingDirectory = dir });
    /// <summary>
    /// Configures the command to be executed with elevated (root) privileges via <c>sudo</c>.
    /// </summary>
    /// <param name="context">The current command builder context.</param>
    /// <returns>The updated <see cref="LinuxCommandBuilderContext"/> with sudo enabled, for further chaining.</returns>
    public static LinuxCommandBuilderContext Sudo(this LinuxCommandBuilderContext context)
        => context.UpdateBuilder(p => p with { Sudo = true });

    /// <summary>
    /// Configures the command execution to preserve the current environment variables instead of using a clean environment.
    /// </summary>
    /// <param name="context">The current command builder context.</param>
    /// <returns>The updated <see cref="LinuxCommandBuilderContext"/> with environment preservation enabled, for further chaining.</returns>
    public static LinuxCommandBuilderContext PreserveEnvironmentVariable(this LinuxCommandBuilderContext context)
        => context.UpdateBuilder(p => p with { PreserveEnvironmentVariable = true });

    /// <summary>
    /// Subscribes a callback that is invoked for each line written to the command's standard output.
    /// </summary>
    /// <param name="context">The current command builder context.</param>
    /// <param name="onConsoleLine">An asynchronous callback receiving each standard-output line as it arrives.</param>
    /// <returns>The updated <see cref="LinuxCommandBuilderContext"/> with the stdout handler registered, for further chaining.</returns>
    public static LinuxCommandBuilderContext ReadConsoleStandardOutput(this LinuxCommandBuilderContext context, Func<string, Task> onConsoleLine)
        => context.UpdateBuilder(p => { p.OnStandardOutput += onConsoleLine; return p; });

    /// <summary>
    /// Subscribes a callback that is invoked for each line written to the command's standard error.
    /// </summary>
    /// <param name="context">The current command builder context.</param>
    /// <param name="onConsoleLine">An asynchronous callback receiving each stderr line as it arrives.</param>
    /// <returns>The updated <see cref="LinuxCommandBuilderContext"/> with the stderr handler registered, for further chaining.</returns>
    public static LinuxCommandBuilderContext ReadConsoleErrorOutput(this LinuxCommandBuilderContext context, Func<string, Task> onConsoleLine)
    => context.UpdateBuilder(p => { p.OnErrorOutput += onConsoleLine; return p; });

    /// <summary>
    /// Subscribes a callback that is invoked for each line written to either the command's standard output or its standard error.
    /// </summary>
    /// <param name="context">The current command builder context.</param>
    /// <param name="onConsoleLine">An asynchronous callback receiving each console line (stdout and stderr) as it arrives.</param>
    /// <returns>The updated <see cref="LinuxCommandBuilderContext"/> with the handler registered on both streams, for further chaining.</returns>
    public static LinuxCommandBuilderContext ReadConsoleOutput(this LinuxCommandBuilderContext context, Func<string, Task> onConsoleLine)
    => context.ReadConsoleErrorOutput(onConsoleLine).ReadConsoleStandardOutput(onConsoleLine);
    /// <summary>
    /// Registers a fail-fast check: while the command runs, each console line is inspected and execution aborts with a new instance of <typeparamref name="T"/> as soon as the check returns <c>true</c>.
    /// </summary>
    /// <typeparam name="T">The exception type thrown when the error check matches; must have a parameterless constructor.</typeparam>
    /// <param name="context">The current command builder context.</param>
    /// <param name="onConsoleErrorCheck">A predicate evaluated against each console line; returning <c>true</c> triggers the fail-fast exception.</param>
    /// <returns>The updated <see cref="LinuxCommandBuilderContext"/> with the fail-fast check registered, for further chaining.</returns>
    public static LinuxCommandBuilderContext FailFastWith<T>(this LinuxCommandBuilderContext context, Func<string, bool> onConsoleErrorCheck) where T : Exception, new()
        => context.FailFastWith(Activator.CreateInstance<T>, onConsoleErrorCheck);

    /// <summary>
    /// Registers a fail-fast check: while the command runs, each console line is inspected and execution aborts with an exception produced by the factory as soon as the check returns <c>true</c>.
    /// </summary>
    /// <typeparam name="T">The exception type thrown when the error check matches.</typeparam>
    /// <param name="context">The current command builder context.</param>
    /// <param name="onExceptionInstance">A factory that creates the exception instance to throw when the error check matches.</param>
    /// <param name="onConsoleErrorCheck">A predicate evaluated against each console line; returning <c>true</c> triggers the fail-fast exception.</param>
    /// <returns>The updated <see cref="LinuxCommandBuilderContext"/> with the fail-fast check registered, for further chaining.</returns>
    public static LinuxCommandBuilderContext FailFastWith<T>(this LinuxCommandBuilderContext context, Func<T> onExceptionInstance, Func<string, bool> onConsoleErrorCheck) where T : Exception
    {
        Func<string, Task> onErrorCheck = (line) =>
        {
            bool failed = onConsoleErrorCheck.Invoke(line);
            if (failed) throw onExceptionInstance.Invoke();
            return Task.CompletedTask;
        };
        context.ReadConsoleErrorOutput(onErrorCheck);
        context.ReadConsoleOutput(onErrorCheck);
        return context;
    }
    /// <summary>
    /// Registers a fail-fast check that throws a <see cref="HostCodedException"/> with the specified code and message when the error check matches.
    /// </summary>
    /// <param name="context">The current command builder context.</param>
    /// <param name="code">The host error code carried by the thrown exception.</param>
    /// <param name="message">The human-readable error message carried by the thrown exception.</param>
    /// <param name="onConsoleErrorCheck">A predicate evaluated against each console line; returning <c>true</c> triggers the fail-fast exception.</param>
    /// <returns>The updated <see cref="LinuxCommandBuilderContext"/> with the coded fail-fast check registered, for further chaining.</returns>
    public static LinuxCommandBuilderContext FailFastWithCoded(this LinuxCommandBuilderContext context, string code, string message, Func<string, bool> onConsoleErrorCheck)
        => context.FailFastWith(() => new HostCodedException(code, message), onConsoleErrorCheck);

    /// <summary>
    /// Registers a fail-fast check that throws a custom <see cref="HostCodedException"/> subclass produced by the factory when the error check matches.
    /// </summary>
    /// <typeparam name="T">The <see cref="HostCodedException"/> subtype thrown when the error check matches.</typeparam>
    /// <param name="context">The current command builder context.</param>
    /// <param name="onExceptionInstance">A factory that creates the coded exception instance to throw when the error check matches.</param>
    /// <param name="onConsoleErrorCheck">A predicate evaluated against each console line; returning <c>true</c> triggers the fail-fast exception.</param>
    /// <returns>The updated <see cref="LinuxCommandBuilderContext"/> with the coded fail-fast check registered, for further chaining.</returns>
    public static LinuxCommandBuilderContext FailFastWithCoded<T>(this LinuxCommandBuilderContext context, Func<T> onExceptionInstance, Func<string, bool> onConsoleErrorCheck) where T : HostCodedException
        => context.FailFastWith(onExceptionInstance, onConsoleErrorCheck);



    /// <summary>
    /// Configures the command to throw a new instance of <typeparamref name="T"/> when it finishes with a non-zero exit code.
    /// </summary>
    /// <typeparam name="T">The exception type thrown on failure; must have a parameterless constructor.</typeparam>
    /// <param name="context">The current command builder context.</param>
    /// <returns>The updated <see cref="LinuxCommandBuilderContext"/> with the exit-code handler registered, for further chaining.</returns>
    public static LinuxCommandBuilderContext ExitCodeFailsWith<T>(this LinuxCommandBuilderContext context) where T : Exception, new()
        => context.ExitCodeFailsWith<T>((code) => Activator.CreateInstance<T>());

    /// <summary>
    /// Configures the command to throw an exception produced by the factory when it finishes with a non-zero exit code.
    /// </summary>
    /// <typeparam name="T">The exception type thrown on failure.</typeparam>
    /// <param name="context">The current command builder context.</param>
    /// <param name="onExceptionInstance">A factory that creates the exception to throw, receiving the non-zero exit code as argument.</param>
    /// <returns>The updated <see cref="LinuxCommandBuilderContext"/> with the exit-code handler registered, for further chaining.</returns>
    public static LinuxCommandBuilderContext ExitCodeFailsWith<T>(this LinuxCommandBuilderContext context, Func<int, T> onExceptionInstance) where T : Exception
        => context.UpdateBuilder(p => { p.ThrowNonZeroExitCode += (code) => throw onExceptionInstance.Invoke(code); return p; });


    /// <summary>
    /// Configures the command to throw a <see cref="HostCodedException"/> with the specified code and message when it finishes with a non-zero exit code.
    /// </summary>
    /// <param name="context">The current command builder context.</param>
    /// <param name="code">The host error code carried by the thrown exception.</param>
    /// <param name="message">The human-readable error message carried by the thrown exception.</param>
    /// <returns>The updated <see cref="LinuxCommandBuilderContext"/> with the coded exit-code handler registered, for further chaining.</returns>
    public static LinuxCommandBuilderContext ExitCodeFailsWithCoded(this LinuxCommandBuilderContext context, string code, string message)
        => context.ExitCodeFailsWithCoded((_) => new HostCodedException(code, message));

    /// <summary>
    /// Configures the command to throw a custom <see cref="HostCodedException"/> subclass produced by the factory when it finishes with a non-zero exit code.
    /// </summary>
    /// <typeparam name="T">The <see cref="HostCodedException"/> subtype thrown on failure.</typeparam>
    /// <param name="context">The current command builder context.</param>
    /// <param name="onExceptionInstance">A factory that creates the coded exception to throw, receiving the non-zero exit code as argument.</param>
    /// <returns>The updated <see cref="LinuxCommandBuilderContext"/> with the coded exit-code handler registered, for further chaining.</returns>
    public static LinuxCommandBuilderContext ExitCodeFailsWithCoded<T>(this LinuxCommandBuilderContext context, Func<int, T> onExceptionInstance) where T : HostCodedException
        => context.UpdateBuilder(p => { p.ThrowNonZeroExitCode += (code) => throw onExceptionInstance.Invoke(code); return p; });




    /// <summary>
    /// Deserializes the command result's payload into an instance of <typeparamref name="T"/>.
    /// </summary>
    /// <typeparam name="T">The target type to deserialize the payload into.</typeparam>
    /// <param name="context">The command execution result whose payload will be deserialized.</param>
    /// <returns>The deserialized payload value of type <typeparamref name="T"/>.</returns>
    /// <exception cref="CommandFailedException">Thrown when the payload is missing or cannot be deserialized into <typeparamref name="T"/>.</exception>
    public static T PayloadAs<T>(this ILinuxCommandResult context)
        where T : notnull
    {
        return DeserializeResult<T>(context.Payload, context);
    }
    /// <summary>
    /// Deserializes the command result's payload into an instance of <typeparamref name="T"/>, falling back to a default value when deserialization fails.
    /// </summary>
    /// <typeparam name="T">The target type to deserialize the payload into.</typeparam>
    /// <param name="context">The command execution result whose payload will be deserialized.</param>
    /// <param name="defaultValue">The value returned when deserialization fails; if non-null it is used, otherwise <c>default</c> of <typeparamref name="T"/> is returned.</param>
    /// <returns>The deserialized payload value, or the fallback default value on failure.</returns>
    public static T PayloadAsOrDefault<T>(this ILinuxCommandResult context, T? defaultValue)
    where T : notnull
    {
        try
        {
            return context.PayloadAs<T>();
        }
        catch
        {
            if (defaultValue != null)
                return defaultValue;
            return default(T)!;
        }
    }

    /// <summary>
    /// Executes the built command and returns its full result.
    /// </summary>
    /// <param name="context">The current command builder context.</param>
    /// <param name="ct">A cancellation token used to abort the execution.</param>
    /// <param name="lineNo">The line number in the source file where this method is called (for debugging purposes).</param>
    /// <param name="file">The path to the source file where this method is called (for debugging purposes).</param>
    /// <param name="method">The name of the method that calls this execution (for debugging purposes).</param>
    /// <returns>A task whose value is the <see cref="ILinuxCommandResult"/> containing stdout, stderr, exit code and payload information.</returns>
    public static async Task<ILinuxCommandResult> ExecAsync(this LinuxCommandBuilderContext context, CancellationToken ct = default, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
        => await context.LinuxCommand.RunCommand(context.CommandBuilder, ct, lineNo, file, method);


    /// <summary>
    /// Executes the built command and deserializes its payload into an instance of <typeparamref name="T"/>.
    /// </summary>
    /// <typeparam name="T">The target type to deserialize the payload into.</typeparam>
    /// <param name="context">The current command builder context.</param>
    /// <param name="ct">A cancellation token used to abort the execution.</param>
    /// <param name="lineNo">The line number in the source file where this method is called (for debugging purposes).</param>
    /// <param name="file">The path to the source file where this method is called (for debugging purposes).</param>
    /// <param name="method">The name of the method that calls this execution (for debugging purposes).</param>
    /// <returns>A task whose value is the deserialized payload of type <typeparamref name="T"/>.</returns>
    /// <exception cref="CommandFailedException">Thrown when the command fails or the payload cannot be deserialized into <typeparamref name="T"/>.</exception>
    public static async Task<T> ExecPayloadAsync<T>(this LinuxCommandBuilderContext context, CancellationToken ct = default, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
        where T : notnull
    {
        var result = await context.ExecAsync(ct, lineNo, file, method);
        return result.PayloadAs<T>();
    }

    /// <summary>
    /// Executes the built command and deserializes its payload into an instance of <typeparamref name="T"/>, falling back to a default value on failure.
    /// </summary>
    /// <typeparam name="T">The target type to deserialize the payload into.</typeparam>
    /// <param name="context">The current command builder context.</param>
    /// <param name="defaultValue">The value returned when deserialization fails; if non-null it is used, otherwise <c>default</c> of <typeparamref name="T"/> is returned.</param>
    /// <param name="ct">A cancellation token used to abort the execution.</param>
    /// <param name="lineNo">The line number in the source file where this method is called (for debugging purposes).</param>
    /// <param name="file">The path to the source file where this method is called (for debugging purposes).</param>
    /// <param name="method">The name of the method that calls this execution (for debugging purposes).</param>
    /// <returns>A task whose value is the deserialized payload, or the fallback default value on failure.</returns>
    public static async Task<T> ExecPayloadOrDefaultAsync<T>(this LinuxCommandBuilderContext context, T? defaultValue, CancellationToken ct = default, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
        where T : notnull
    {
        var result = await context.ExecAsync(ct);
        return result.PayloadAsOrDefault(defaultValue);
    }
    private static T DeserializeResult<T>(string? input, ILinuxCommandResult result)
    where T : notnull
    {
        try
        {
            return result.DeserializeResult<T>(input);
        }
        catch (Exception ex)
        {
            throw new CommandFailedException(result.StandardOutput, result.StandardError, ex.Message);
        }
    }

    /// <summary>
    /// Executes the built command and deserializes its standard output into an instance of <typeparamref name="T"/>.
    /// </summary>
    /// <typeparam name="T">The target type to deserialize the standard output into.</typeparam>
    /// <param name="context">The current command builder context.</param>
    /// <param name="ct">A cancellation token used to abort the execution.</param>
    /// <param name="lineNo">The line number in the source file where this method is called (for debugging purposes).</param>
    /// <param name="file">The path to the source file where this method is called (for debugging purposes).</param>
    /// <param name="method">The name of the method that calls this execution (for debugging purposes).</param>
    /// <returns>A task whose value is the deserialized standard output of type <typeparamref name="T"/>.</returns>
    /// <exception cref="CommandFailedException">Thrown when the command fails or the standard output cannot be deserialized into <typeparamref name="T"/>.</exception>
    public static async Task<T> ExecOutputAsync<T>(this LinuxCommandBuilderContext context, CancellationToken ct = default, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
        where T : notnull
    {
        var result = await context.ExecAsync(ct, lineNo, file, method);
        return DeserializeResult<T>(result.StandardOutput, result);
    }

    /// <summary>
    /// Executes the built command and deserializes its standard output into an instance of <typeparamref name="T"/>, falling back to a default value on failure.
    /// </summary>
    /// <typeparam name="T">The target type to deserialize the standard output into.</typeparam>
    /// <param name="context">The current command builder context.</param>
    /// <param name="defaultValue">The value returned when deserialization fails; if non-null it is used, otherwise <c>default</c> of <typeparamref name="T"/> is returned.</param>
    /// <param name="ct">A cancellation token used to abort the execution.</param>
    /// <param name="lineNo">The line number in the source file where this method is called (for debugging purposes).</param>
    /// <param name="file">The path to the source file where this method is called (for debugging purposes).</param>
    /// <param name="method">The name of the method that calls this execution (for debugging purposes).</param>
    /// <returns>A task whose value is the deserialized standard output, or the fallback default value on failure.</returns>
    public static async Task<T> ExecOutputOrDefaultAsync<T>(this LinuxCommandBuilderContext context, T? defaultValue, CancellationToken ct = default, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
        where T : notnull
    {
        try
        {
            return await context.ExecOutputAsync<T>(ct, lineNo, file, method);
        }
        catch
        {
            if (defaultValue != null)
                return defaultValue;
            return default(T)!;
        }

    }



}
