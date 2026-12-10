using System.ComponentModel.DataAnnotations;

namespace TaskFlowApi.Validation;

/// <summary>
/// Дата должна быть в будущем, если указана.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
public sealed class FutureDateAttribute : ValidationAttribute
{
    public FutureDateAttribute()
    {
        ErrorMessage = "DueDate must be in the future.";
    }

    public override bool IsValid(object? value)
    {
        if (value is null)
            return true;

        if (value is DateTime date)
            return date > DateTime.UtcNow;

        return false;
    }
}
