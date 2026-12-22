using System.Text;

namespace ClassicMacIde.Core.Testing;

/// <summary>
/// The play-throughs of Metro Planner, one per ending, as host key scripts. They follow the template's default data
/// (scenario 1, the Green Valley terrain): the win builds one block of roads, power, shops, industry, housing and parks;
/// the others spend the funds on power plants (bankrupt) or raise the tax to its limit (dismissed). Editing the Data
/// tables can make a script fail, which is what the Tests pane is there to show.
/// </summary>
internal static class MetroScripts
{
    public static string? Keys(string ending) => ending switch
    {
        "win" => Win(),
        "bankrupt" => Bankrupt(),
        "dismissed" => new string('+', 13) + new string('n', 6),
        "quit" => "q",
        _ => null,
    };

    private static string Win()
    {
        var plan = new Pen();
        plan.Tool('6'); plan.Put(16, 9);                         // power plant next to the start cell
        plan.Tool('4'); plan.Line(9, 24, 10);                    // main street
        plan.Tool('5'); plan.Put(25, 10);                        // power line that joins the two rows of zones
        plan.Tool('2'); plan.Line(10, 14, 9);                    // shops
        plan.Tool('1'); plan.Put(15, 9);
        plan.Tool('3'); plan.Line(17, 24, 9);                    // industry
        plan.Tool('1'); plan.Put(25, 9); plan.Line(10, 25, 11);  // housing
        plan.Tool('7'); foreach (var x in new[] { 12, 17, 22 }) plan.Put(x, 12);   // parks raise the land value
        plan.Tool('9'); plan.Put(26, 10);                        // fire station
        plan.Tool('8'); plan.Put(8, 11);                         // police station
        plan.Months(45);
        return plan.ToString();
    }

    private static string Bankrupt()
    {
        var plan = new Pen();
        plan.Tool('6');
        plan.Line(16, 28, 9);                                    // thirteen power plants use up the funds and their upkeep does the rest
        plan.Months(8);
        return plan.ToString();
    }

    private sealed class Pen
    {
        private readonly StringBuilder _keys = new();
        private int _x = 16, _y = 9;

        public void Tool(char key) => _keys.Append(key);

        public void Put(int x, int y)
        {
            _keys.Append('d', Math.Max(0, x - _x)).Append('a', Math.Max(0, _x - x));
            _keys.Append('s', Math.Max(0, y - _y)).Append('w', Math.Max(0, _y - y));
            _x = x;
            _y = y;
            _keys.Append(' ');
        }

        public void Line(int from, int to, int y)
        {
            for (var x = from; x <= to; x++) Put(x, y);
        }

        public void Months(int count) => _keys.Append('n', count);

        public override string ToString() => _keys.ToString();
    }
}
