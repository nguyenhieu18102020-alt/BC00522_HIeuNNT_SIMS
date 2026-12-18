using System.Diagnostics;
using System.Reflection;

namespace SIMS.Tests.Framework;

/// <summary>Marks a public method as a test. The optional id is the test-case number of the test plan (TC01...).</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class FactAttribute : Attribute
{
    public string? Id { get; }
    public FactAttribute(string? id = null) => Id = id;
}

public sealed class AssertException : Exception
{
    public AssertException(string message) : base(message) { }
}

/// <summary>Lets a test print a measurement; the runner shows it above the result line.</summary>
public static class TestOutput
{
    [ThreadStatic] private static List<string>? _lines;

    public static void WriteLine(string text) => (_lines ??= []).Add(text);

    internal static List<string> Drain()
    {
        var lines = _lines ?? [];
        _lines = null;
        return lines;
    }
}

public static class Assert
{
    public static void True(bool condition, string? message = null)
    {
        if (!condition) throw new AssertException(message ?? "Expected true but was false.");
    }

    public static void False(bool condition, string? message = null)
    {
        if (condition) throw new AssertException(message ?? "Expected false but was true.");
    }

    public static void Equal<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new AssertException($"Expected: {expected}\n  Actual:   {actual}");
    }

    public static void NotEqual<T>(T notExpected, T actual)
    {
        if (EqualityComparer<T>.Default.Equals(notExpected, actual))
            throw new AssertException($"Did not expect: {notExpected}");
    }

    public static void Null(object? value)
    {
        if (value is not null) throw new AssertException($"Expected null but was: {value}");
    }

    public static void NotNull(object? value, string? message = null)
    {
        if (value is null) throw new AssertException(message ?? "Expected a value but was null.");
    }

    public static void Contains(string expectedPart, string? actual)
    {
        if (actual is null || !actual.Contains(expectedPart, StringComparison.OrdinalIgnoreCase))
            throw new AssertException($"Expected text containing: {expectedPart}\n  Actual: {actual}");
    }

    public static void InRange(double actual, double low, double high)
    {
        if (actual < low || actual > high)
            throw new AssertException($"Expected a value from {low} to {high} but was {actual}");
    }

    /// <summary>Passes when the action throws T or a subclass of T.</summary>
    public static T Throws<T>(Action action) where T : Exception
    {
        try
        {
            action();
        }
        catch (T ex)
        {
            return ex;
        }
        catch (Exception ex)
        {
            throw new AssertException($"Expected {typeof(T).Name} but {ex.GetType().Name} was thrown: {ex.Message}");
        }
        throw new AssertException($"Expected {typeof(T).Name} but nothing was thrown.");
    }
}

/// <summary>Finds every [Fact] method, runs each one on a new instance of its class and prints the result.</summary>
public static class TestRunner
{
    public static int Run(Assembly assembly)
    {
        var tests = assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false, IsPublic: true })
            .OrderBy(t => t.Name, StringComparer.Ordinal)
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => m.GetCustomAttribute<FactAttribute>() is not null)
                .OrderBy(m => m.Name, StringComparer.Ordinal)
                .Select(m => (Type: t, Method: m)))
            .ToList();

        Console.WriteLine($"Test run for {assembly.GetName().Name}.dll (.NET {Environment.Version})");
        Console.WriteLine($"Starting test execution, please wait...  {tests.Count} tests discovered");
        Console.WriteLine();

        var total = Stopwatch.StartNew();
        int passed = 0, failed = 0;

        foreach (var (type, method) in tests)
        {
            var id = method.GetCustomAttribute<FactAttribute>()!.Id;
            var name = (id is null ? "" : id + " ") + $"{type.Name}.{method.Name}";
            var sw = Stopwatch.StartNew();
            Exception? error = null;

            try
            {
                var instance = Activator.CreateInstance(type)!;
                try
                {
                    var result = method.Invoke(instance, null);
                    if (result is Task task) task.GetAwaiter().GetResult();
                }
                finally
                {
                    (instance as IDisposable)?.Dispose();
                }
            }
            catch (TargetInvocationException ex)
            {
                error = ex.InnerException ?? ex;
            }
            catch (Exception ex)
            {
                error = ex;
            }
            sw.Stop();

            foreach (var line in TestOutput.Drain()) Console.WriteLine($"          {line}");

            if (error is null)
            {
                passed++;
                Write(ConsoleColor.Green, "  Passed ");
                Console.WriteLine($"{name} [{sw.ElapsedMilliseconds:N0} ms]");
            }
            else
            {
                failed++;
                Write(ConsoleColor.Red, "  Failed ");
                Console.WriteLine($"{name} [{sw.ElapsedMilliseconds:N0} ms]");
                Console.WriteLine($"    {error.GetType().Name}: {error.Message}");
            }
        }

        total.Stop();
        Console.WriteLine();
        if (failed == 0) Write(ConsoleColor.Green, "Passed!");
        else Write(ConsoleColor.Red, "Failed!");
        Console.WriteLine($"  - Failed: {failed}, Passed: {passed}, Skipped: 0, Total: {tests.Count}, Duration: {total.Elapsed.TotalSeconds:0.0} s");
        return failed == 0 ? 0 : 1;
    }

    private static void Write(ConsoleColor colour, string text)
    {
        var old = Console.ForegroundColor;
        Console.ForegroundColor = colour;
        Console.Write(text);
        Console.ForegroundColor = old;
    }
}
