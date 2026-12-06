namespace StickerParty.Domain.Scoring;

public sealed record Standing(Guid PlayerId, string Nickname, int Score, int Placement);

public static class ScoreCalculator
{
    public const int PointsPerVote = 100;
    public const int RoundWinnerBonus = 50;
    public const int PointsPerCorrectGuess = 100;
    public const int PointsPerGuessedCreation = 50;

    /// <summary>
    /// Points per author for one round: 100 per vote received, plus a bonus for the
    /// most-voted creation. Tied leaders all receive the bonus. Zero votes give no bonus.
    /// </summary>
    public static IReadOnlyDictionary<Guid, int> CalculateRoundPoints(
        IEnumerable<(Guid SubmissionId, Guid AuthorId)> submissions,
        IEnumerable<Guid> votedSubmissionIds)
    {
        var votesPerSubmission = votedSubmissionIds
            .GroupBy(id => id)
            .ToDictionary(g => g.Key, g => g.Count());

        var points = new Dictionary<Guid, int>();
        var topVotes = votesPerSubmission.Count == 0 ? 0 : votesPerSubmission.Values.Max();

        foreach (var (submissionId, authorId) in submissions)
        {
            var votes = votesPerSubmission.GetValueOrDefault(submissionId);
            var awarded = votes * PointsPerVote;
            if (topVotes > 0 && votes == topVotes)
            {
                awarded += RoundWinnerBonus;
            }

            points[authorId] = points.GetValueOrDefault(authorId) + awarded;
        }

        return points;
    }

    /// <summary>
    /// Secret Prompt points for one round: 100 for each prompt a player guesses right, and 50 to the
    /// author for each player who guessed their prompt (a clear picture pays off).
    /// </summary>
    public static IReadOnlyDictionary<Guid, int> CalculateGuessPoints(
        IEnumerable<(Guid SubmissionId, Guid AuthorId, int CorrectOption)> submissions,
        IEnumerable<(Guid GuesserId, Guid SubmissionId, int Option)> guesses)
    {
        var bySubmission = submissions.ToDictionary(s => s.SubmissionId);
        var points = bySubmission.Values.ToDictionary(s => s.AuthorId, _ => 0);

        foreach (var (guesserId, submissionId, option) in guesses)
        {
            if (!bySubmission.TryGetValue(submissionId, out var submission) || submission.CorrectOption != option)
            {
                continue;
            }

            points[guesserId] = points.GetValueOrDefault(guesserId) + PointsPerCorrectGuess;
            points[submission.AuthorId] += PointsPerGuessedCreation;
        }

        return points;
    }

    /// <summary>
    /// Versus points for one round: 100 per vote, and 50 to the winner of each duel (more votes than
    /// the other side). A duel where only one side handed something in is won without a vote.
    /// </summary>
    public static IReadOnlyDictionary<Guid, int> CalculateDuelPoints(
        IEnumerable<IReadOnlyList<(Guid SubmissionId, Guid AuthorId)>> duels,
        IEnumerable<Guid> votedSubmissionIds)
    {
        var votesPerSubmission = votedSubmissionIds
            .GroupBy(id => id)
            .ToDictionary(g => g.Key, g => g.Count());
        var points = new Dictionary<Guid, int>();

        foreach (var duel in duels)
        {
            var votes = duel.Select(s => votesPerSubmission.GetValueOrDefault(s.SubmissionId)).ToList();
            for (var i = 0; i < duel.Count; i++)
            {
                var won = duel.Count == 1 || (duel.Count == 2 && votes[i] > votes[1 - i]);
                points[duel[i].AuthorId] = points.GetValueOrDefault(duel[i].AuthorId) +
                    (votes[i] * PointsPerVote) + (won ? RoundWinnerBonus : 0);
            }
        }

        return points;
    }

    /// <summary>Highest score first. Equal scores share a placement (1, 1, 3, ...).</summary>
    public static IReadOnlyList<Standing> Rank(IEnumerable<(Guid PlayerId, string Nickname, int Score)> players)
    {
        var ordered = players
            .OrderByDescending(p => p.Score)
            .ThenBy(p => p.Nickname, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var standings = new List<Standing>(ordered.Count);
        for (var i = 0; i < ordered.Count; i++)
        {
            var placement = i > 0 && ordered[i].Score == ordered[i - 1].Score
                ? standings[i - 1].Placement
                : i + 1;
            standings.Add(new Standing(ordered[i].PlayerId, ordered[i].Nickname, ordered[i].Score, placement));
        }

        return standings;
    }
}
