namespace Verdict.Modules.AccessModel.Domain;

internal readonly record struct RoleId
{
    public Guid Value { get; }

    public RoleId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("RoleId cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public static RoleId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}
