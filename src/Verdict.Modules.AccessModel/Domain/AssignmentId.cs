namespace Verdict.Modules.AccessModel.Domain;

internal readonly record struct AssignmentId
{
    public Guid Value { get; }

    public AssignmentId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("AssignmentId cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public static AssignmentId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}
