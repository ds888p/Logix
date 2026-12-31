namespace Logix.Core.Validation;

public enum ValidationSeverity
{
    Warning,
    Error
}

public sealed record ProjectValidationIssue(
    ValidationSeverity Severity,
    string Code,
    string Message,
    Guid? BlockId = null,
    Guid? ConnectionId = null);
