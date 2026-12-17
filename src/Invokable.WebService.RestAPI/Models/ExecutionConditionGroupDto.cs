using Invokable.Conditions;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Invokable.WebService.RestAPI.Models;

/// <summary>Describes a registered execution condition group in the REST API.</summary>
public sealed class ExecutionConditionGroupDto
{
    /// <summary>Gets the full name of the condition group type.</summary>
    public string Type { get; init; } = string.Empty;

    /// <summary>Gets the full names of the condition types evaluated by the group, in evaluation order.</summary>
    public IReadOnlyCollection<string> ConditionTypes { get; init; } = Array.Empty<string>();

    /// <summary>Creates a DTO from a condition group.</summary>
    /// <param name="group">The registered condition group.</param>
    public static ExecutionConditionGroupDto FromGroup(IExecutionConditionGroup group)
    {
        ArgumentNullException.ThrowIfNull(group);

        var conditionTypes = group is IExecutionConditionGroup<IExecutionCondition> typedGroup
            ? typedGroup.ExecutionConditions.Select(condition => condition.GetType().FullName ?? condition.GetType().Name).ToArray()
            : Array.Empty<string>();

        return new ExecutionConditionGroupDto
        {
            Type = group.GetType().FullName ?? group.GetType().Name,
            ConditionTypes = conditionTypes
        };
    }
}
