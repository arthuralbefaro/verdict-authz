namespace Verdict.Modules.AccessModel.Domain;

internal readonly record struct PermissionId
{
    public Guid Value { get; }

    public PermissionId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("PermissionId cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public static PermissionId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}
