using System.Globalization;
using StackDuel.Server.Features.Problems.Domain.ValueObjects;

namespace StackDuel.Server.Features.Problems.Generation;

internal sealed class ConstraintSet(IReadOnlyList<ProblemConstraint> constraints)
{
    private const string LengthSuffix = ".length";

    private readonly Dictionary<string, decimal> _known = new(StringComparer.Ordinal);

    public string? Method { get; set; }

    public void Remember(string subject, decimal value) => _known[subject] = value;

    public decimal? Recall(string subject) => _known.TryGetValue(subject, out decimal value) ? value : null;

    public void Forget(string subject)
    {
        foreach (string known in _known.Keys.Where(known => Root(known) == subject).ToList())
            _known.Remove(known);
    }

    public bool Has(string kind, string subject) => Find(kind, subject) is not null;

    public ProblemConstraint? Find(string kind, string? subject) =>
        (Method is null ? null : Exact(kind, $"{Method}.{subject}")) ?? Exact(kind, subject);

    public ProblemConstraint Require(string kind, string? subject) =>
        Find(kind, subject)
        ?? throw new InputGenerationException(
            subject is null ? $"Add a '{kind}' constraint." : $"Add a '{kind}' constraint for '{subject}'."
        );

    public (decimal Minimum, decimal Maximum) Range(string kind, string? subject)
    {
        ProblemConstraint constraint = Require(kind, subject);
        decimal minimum = constraint.Minimum ?? Limit(constraint.MinimumSubject!, subject);
        decimal maximum = constraint.Maximum ?? Limit(constraint.MaximumSubject!, subject);

        return minimum <= maximum
            ? (minimum, maximum)
            : throw new InputGenerationException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The smallest '{subject}' ({minimum}) is above the largest ({maximum})."
                )
            );
    }

    public IEnumerable<string> Dependencies(string parameter) =>
        constraints
            .Where(constraint =>
                constraint.Subject is not null
                && Root(Method is null ? constraint.Subject : WithoutMethod(constraint.Subject)) == parameter
            )
            .SelectMany(constraint => new[] { constraint.MinimumSubject, constraint.MaximumSubject })
            .OfType<string>()
            .Select(Root)
            .Where(root => root != parameter);

    private ProblemConstraint? Exact(string kind, string? subject) =>
        constraints.FirstOrDefault(constraint => constraint.Kind == kind && constraint.Subject == subject);

    private decimal Limit(string reference, string? subject) =>
        Recall(reference)
        ?? throw new InputGenerationException($"'{subject}' is limited by '{reference}', which has no value yet.");

    private string WithoutMethod(string subject) =>
        subject.StartsWith($"{Method}.", StringComparison.Ordinal) ? subject[(Method!.Length + 1)..] : subject;

    private static string Root(string subject)
    {
        string name = subject.EndsWith(LengthSuffix, StringComparison.Ordinal)
            ? subject[..^LengthSuffix.Length]
            : subject;

        return name.Split('[')[0];
    }
}
