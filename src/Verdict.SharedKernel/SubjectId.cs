namespace Verdict.SharedKernel;

public readonly record struct SubjectId
{
    public string Value { get; }

    public SubjectId(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("SubjectId cannot be null or whitespace.", nameof(value));
        }

        Value = value;
    }

    public override string ToString() => Value;
}
