using System.Text;

namespace ClassicMacIde.Core.Testing;

/// <summary>
/// The compact text form of a host key script used in the engine catalog: a run of four or more equal characters is
/// written <c>c~n~</c> (for example <c>.~140~</c> is 140 idle frames); every other character stands for itself.
/// </summary>
internal static class GameKeyScript
{
    public static string Decode(string encoded)
    {
        var text = new StringBuilder();
        for (var i = 0; i < encoded.Length; i++)
        {
            var c = encoded[i];
            if (i + 1 < encoded.Length && encoded[i + 1] == '~')
            {
                var end = encoded.IndexOf('~', i + 2);
                text.Append(c, int.Parse(encoded.AsSpan(i + 2, end - i - 2)));
                i = end;
            }
            else
            {
                text.Append(c);
            }
        }

        return text.ToString();
    }

    public static string Encode(string script)
    {
        var text = new StringBuilder();
        for (var i = 0; i < script.Length;)
        {
            var run = 1;
            while (i + run < script.Length && script[i + run] == script[i]) run++;
            if (run >= 4) text.Append(script[i]).Append('~').Append(run).Append('~');
            else text.Append(script[i], run);
            i += run;
        }

        return text.ToString();
    }
}
