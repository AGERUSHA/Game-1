namespace Game1.Services;

/// <summary>
/// Glicko-2 rating (Mark Glickman, 2012): a rating, its deviation (how sure we are) and volatility.
/// A team match of N players is scored as pairwise games between everyone by final rank.
/// </summary>
public static class Glicko2
{
    public const double DefaultRating = 1500, DefaultRd = 350, DefaultVol = 0.06, Tau = 0.5;
    private const double Scale = 173.7178, Eps = 0.000001;

    public record Player(double Rating = DefaultRating, double Rd = DefaultRd, double Vol = DefaultVol);
    /// <summary>One game against an opponent: Score 1 = win, 0.5 = draw, 0 = loss.</summary>
    public record Game(Player Opponent, double Score);

    private static double G(double phi) => 1 / Math.Sqrt(1 + 3 * phi * phi / (Math.PI * Math.PI));
    private static double E(double mu, double muJ, double phiJ) => 1 / (1 + Math.Exp(-G(phiJ) * (mu - muJ)));

    /// <summary>The player's rating after one rating period with these games (no games → only RD grows).</summary>
    public static Player Rate(Player p, IReadOnlyList<Game> games)
    {
        var mu = (p.Rating - 1500) / Scale;
        var phi = p.Rd / Scale;
        if (games.Count == 0)
        {
            var phiStar = Math.Sqrt(phi * phi + p.Vol * p.Vol);
            return p with { Rd = Math.Min(DefaultRd, phiStar * Scale) };
        }

        double vInv = 0, deltaSum = 0;
        foreach (var g in games)
        {
            var muJ = (g.Opponent.Rating - 1500) / Scale;
            var phiJ = g.Opponent.Rd / Scale;
            var e = E(mu, muJ, phiJ);
            vInv += G(phiJ) * G(phiJ) * e * (1 - e);
            deltaSum += G(phiJ) * (g.Score - e);
        }
        var v = 1 / vInv;
        var delta = v * deltaSum;

        // new volatility (Illinois algorithm)
        var a = Math.Log(p.Vol * p.Vol);
        double F(double x) => Math.Exp(x) * (delta * delta - phi * phi - v - Math.Exp(x)) / (2 * Math.Pow(phi * phi + v + Math.Exp(x), 2)) - (x - a) / (Tau * Tau);
        double A = a, B;
        if (delta * delta > phi * phi + v) B = Math.Log(delta * delta - phi * phi - v);
        else
        {
            var k = 1;
            while (F(a - k * Tau) < 0) k++;
            B = a - k * Tau;
        }
        double fA = F(A), fB = F(B);
        for (var i = 0; i < 100 && Math.Abs(B - A) > Eps; i++)
        {
            var C = A + (A - B) * fA / (fB - fA);
            var fC = F(C);
            if (fC * fB <= 0) { A = B; fA = fB; } else fA /= 2;
            B = C; fB = fC;
        }
        var vol = Math.Exp(A / 2);

        var phiStar2 = Math.Sqrt(phi * phi + vol * vol);
        var phiNew = 1 / Math.Sqrt(1 / (phiStar2 * phiStar2) + 1 / v);
        var muNew = mu + phiNew * phiNew * deltaSum;
        return new Player(muNew * Scale + 1500, Math.Min(DefaultRd, phiNew * Scale), vol);
    }

    /// <summary>A match with a final ranking (1 = best; equal ranks draw): every player is rated against every other.</summary>
    public static Dictionary<T, Player> RateMatch<T>(IReadOnlyDictionary<T, (Player Before, int Rank)> players) where T : notnull =>
        players.ToDictionary(x => x.Key, x => Rate(x.Value.Before, players.Where(o => !o.Key.Equals(x.Key))
            .Select(o => new Game(o.Value.Before, x.Value.Rank < o.Value.Rank ? 1 : x.Value.Rank == o.Value.Rank ? 0.5 : 0)).ToList()));
}
