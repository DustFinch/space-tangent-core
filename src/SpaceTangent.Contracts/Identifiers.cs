// SPDX-License-Identifier: GPL-2.0-or-later
namespace SpaceTangent.Contracts;

public readonly record struct ObjectId
{
    public ObjectId(string value)
    {
        Value = CanonicalId.Validate(value);
        // Older scenes can carry the zero-padded numeric field from a TLE.
        // Match it to a space-padded import without changing Alpha-5 or other namespaces.
        const string prefix = "norad/";
        if (value.Length <= prefix.Length + 5 && value.StartsWith("norad/0", StringComparison.Ordinal))
        {
            var number = value.AsSpan(prefix.Length);
            if (!number.ContainsAnyExceptInRange('0', '9'))
            {
                var digits = number.TrimStart('0');
                Value = digits.IsEmpty ? "norad/0" : string.Concat(prefix, digits);
            }
        }
    }
    public string Value { get; }
}

public readonly record struct FrameId
{
    public FrameId(string value) => Value = CanonicalId.Validate(value);
    public string Value { get; }
}

internal static class CanonicalId
{
    internal static string Validate(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        foreach (char character in value)
        {
            if (!(char.IsAsciiLetterOrDigit(character) || character is '/' or '-' or '_'))
                throw new ArgumentException("IDs contain ASCII letters, digits, slashes, hyphens and underscores.", nameof(value));
        }
        return value;
    }
}
