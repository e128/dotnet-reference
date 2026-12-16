using Microsoft.CodeAnalysis;

namespace E128.Analyzers;

internal sealed class TaskSymbols
{
    private readonly INamedTypeSymbol _task;
    private readonly INamedTypeSymbol _taskOfT;
    private readonly INamedTypeSymbol? _valueTask;
    private readonly INamedTypeSymbol? _valueTaskOfT;

    private TaskSymbols(INamedTypeSymbol task, INamedTypeSymbol taskOfT, INamedTypeSymbol? valueTask, INamedTypeSymbol? valueTaskOfT)
    {
        _task = task;
        _taskOfT = taskOfT;
        _valueTask = valueTask;
        _valueTaskOfT = valueTaskOfT;
    }

    internal static TaskSymbols? Create(Compilation compilation)
    {
        var task = FrameworkTypes.ResolveUnique(compilation, "System.Threading.Tasks.Task");
        var taskOfT = FrameworkTypes.ResolveUnique(compilation, "System.Threading.Tasks.Task`1");

        return task is null || taskOfT is null
            ? null
            : new TaskSymbols(
                task,
                taskOfT,
                FrameworkTypes.ResolveUnique(compilation, "System.Threading.Tasks.ValueTask"),
                FrameworkTypes.ResolveUnique(compilation, "System.Threading.Tasks.ValueTask`1"));
    }

    internal bool IsTask(ITypeSymbol? type)
    {
        return SymbolEqualityComparer.Default.Equals(type, _task);
    }

    internal bool IsValueTask(ITypeSymbol? type)
    {
        return _valueTask is not null && SymbolEqualityComparer.Default.Equals(type, _valueTask);
    }

    internal bool IsTaskOfT(ITypeSymbol? type)
    {
        return TypeHierarchy.IsConstructedFrom(type, _taskOfT);
    }

    internal bool IsPassthroughTaskType(ITypeSymbol? type)
    {
        return IsTask(type)
            || IsTaskOfT(type)
            || SymbolEqualityComparer.Default.Equals(type, _valueTask)
            || TypeHierarchy.IsConstructedFrom(type, _valueTaskOfT);
    }

    internal bool IsNestedTask(ITypeSymbol? type)
    {
        return type is INamedTypeSymbol named
            && TypeHierarchy.IsConstructedFrom(named, _taskOfT)
            && (IsTask(named.TypeArguments[0]) || IsTaskOfT(named.TypeArguments[0]));
    }

    internal bool IsTaskOfTask(ITypeSymbol? type)
    {
        return type is INamedTypeSymbol named
            && TypeHierarchy.IsConstructedFrom(named, _taskOfT)
            && IsTask(named.TypeArguments[0]);
    }

    internal bool IsDeclaredOnTaskOfT(IMethodSymbol method)
    {
        return TypeHierarchy.IsConstructedFrom(method.ContainingType, _taskOfT);
    }
}
