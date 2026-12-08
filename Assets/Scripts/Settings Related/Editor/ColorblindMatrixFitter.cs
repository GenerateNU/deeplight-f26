using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Fits a colour-correction matrix per type of colourblindness against this game's palette,
/// and writes out the C# to paste into ScreenFilter.GetCorrectionMatrix.
///
/// The textbook daltonize shift optimises for average colour. A specific game's palette is not
/// average, and on ours the generic matrices measurably made several important pairs harder to
/// tell apart. This maximises the separation of the pairs that actually matter instead.
///
/// Tools > Colorblind > Fit Correction Matrices.
/// </summary>
public class ColorblindMatrixFitter : EditorWindow
{
    private ColorblindPalette palette;
    private Vector2 scroll;
    private string report = "";
    private string generatedCode = "";

    /// <summary>Vienot-style dichromat simulation matrices, sRGB space, row-major.</summary>
    private static readonly Dictionary<string, float[]> Simulations = new Dictionary<string, float[]>
    {
        { "Protanope", new[] { 0.567f, 0.433f, 0.000f,
                               0.558f, 0.442f, 0.000f,
                               0.000f, 0.242f, 0.758f } },
        { "Deuteranope", new[] { 0.625f, 0.375f, 0.000f,
                                 0.700f, 0.300f, 0.000f,
                                 0.000f, 0.300f, 0.700f } },
        { "Tritanope", new[] { 0.950f, 0.050f, 0.000f,
                               0.000f, 0.433f, 0.567f,
                               0.000f, 0.475f, 0.525f } },
    };

    [MenuItem("Tools/Colorblind/Fit Correction Matrices")]
    private static void Open()
    {
        GetWindow<ColorblindMatrixFitter>("Colorblind Fit").minSize = new Vector2(460, 420);
    }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "Fits one correction matrix per colourblindness type against the palette, then " +
            "prints the C# to paste into ScreenFilter.GetCorrectionMatrix.\n\n" +
            "Pick the palette colours with the eyedropper off your real materials - the fit is " +
            "only as good as the colours you give it.",
            MessageType.Info);

        palette = (ColorblindPalette)EditorGUILayout.ObjectField(
            "Palette", palette, typeof(ColorblindPalette), false);

        using (new EditorGUI.DisabledScope(palette == null || palette.entries.Count < 2))
        {
            if (GUILayout.Button("Fit matrices", GUILayout.Height(30)))
            { Fit(); }
        }

        if (!string.IsNullOrEmpty(report))
        {
            EditorGUILayout.Space();
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();

            if (GUILayout.Button("Copy C# to clipboard"))
            {
                EditorGUIUtility.systemCopyBuffer = generatedCode;
                ShowNotification(new GUIContent("Copied"));
            }
        }
    }

    // ------------------------------------- The fit ---------------------------------------- //

    private void Fit()
    {
        int count = palette.entries.Count;

        // Colours as a flat array of linear-indexed rgb triples. Unity's Color from the picker
        // is already gamma-encoded sRGB, which is the space the shader applies the matrix in.
        var colours = new float[count * 3];
        for (int i = 0; i < count; i++)
        {
            Color c = palette.entries[i].color;
            colours[i * 3 + 0] = c.r;
            colours[i * 3 + 1] = c.g;
            colours[i * 3 + 2] = c.b;
        }

        // Every pair, with its weight.
        var pairA = new List<int>();
        var pairB = new List<int>();
        var pairWeight = new List<float>();

        for (int i = 0; i < count; i++)
        {
            for (int j = i + 1; j < count; j++)
            {
                pairA.Add(i);
                pairB.Add(j);
                pairWeight.Add(Mathf.Max(0.01f,
                    palette.WeightFor(palette.entries[i].role, palette.entries[j].role)));
            }
        }

        var text = new StringBuilder();
        var code = new StringBuilder();

        text.AppendLine($"{count} colours, {pairA.Count} pairs.");
        text.AppendLine();

        foreach (KeyValuePair<string, float[]> mode in Simulations)
        {
            float[] sim = mode.Value;

            Measure(Identity(), sim, colours, pairA, pairB,
                out float worstBefore, out float meanBefore);

            float[] fitted = Optimise(sim, colours, count, pairA, pairB, pairWeight);

            Measure(fitted, sim, colours, pairA, pairB,
                out float worstAfter, out float meanAfter);

            text.AppendLine($"=== {mode.Key} ===");
            text.AppendLine($"  worst pair  {worstBefore:F3} -> {worstAfter:F3}" +
                            $"  ({worstAfter / Mathf.Max(worstBefore, 1e-5f):F2}x)");
            text.AppendLine($"  mean        {meanBefore:F3} -> {meanAfter:F3}" +
                            $"  ({meanAfter / Mathf.Max(meanBefore, 1e-5f):F2}x)");
            text.AppendLine(WorstPairs(fitted, sim, colours, pairA, pairB, 4));
            text.AppendLine();

            code.AppendLine($"ColorblindMode.{mode.Key} => new[]");
            code.AppendLine("{");
            for (int row = 0; row < 3; row++)
            {
                code.AppendLine($"    {fitted[row * 3 + 0],8:F4}f, {fitted[row * 3 + 1],8:F4}f, " +
                                $"{fitted[row * 3 + 2],8:F4}f{(row < 2 ? "," : "")}");
            }
            code.AppendLine("},");
        }

        report = text.ToString();
        generatedCode = code.ToString();
        Debug.Log(report + "\n" + generatedCode);
    }

    /// <summary>
    /// Six free parameters become a 3x3 whose rows each sum to 1. Rows summing to 1 keeps greys
    /// and whites neutral - a matrix that tints those reads as broken however well it separates
    /// everything else.
    /// </summary>
    private static float[] BuildMatrix(double[] p)
    {
        var m = new float[9];
        for (int row = 0; row < 3; row++)
        {
            float a = (float)p[row * 2];
            float b = (float)p[row * 2 + 1];
            m[row * 3 + 0] = a;
            m[row * 3 + 1] = b;
            m[row * 3 + 2] = 1f - a - b;
        }
        return m;
    }

    private static float[] Identity() => new float[] { 1, 0, 0, 0, 1, 0, 0, 0, 1 };

    private static void Apply(float[] m, float[] src, int i, out float r, out float g, out float b)
    {
        float x = src[i * 3], y = src[i * 3 + 1], z = src[i * 3 + 2];
        r = m[0] * x + m[1] * y + m[2] * z;
        g = m[3] * x + m[4] * y + m[5] * z;
        b = m[6] * x + m[7] * y + m[8] * z;
    }

    /// <summary>How the given colour looks to this dichromat after correction, clipped to gamut.</summary>
    private static void Seen(float[] correction, float[] sim, float[] colours, int index,
                             out float r, out float g, out float b)
    {
        Apply(correction, colours, index, out float cr, out float cg, out float cb);
        cr = Mathf.Clamp01(cr);
        cg = Mathf.Clamp01(cg);
        cb = Mathf.Clamp01(cb);

        r = sim[0] * cr + sim[1] * cg + sim[2] * cb;
        g = sim[3] * cr + sim[4] * cg + sim[5] * cb;
        b = sim[6] * cr + sim[7] * cg + sim[8] * cb;
    }

    private static float Separation(float[] correction, float[] sim, float[] colours, int a, int b)
    {
        Seen(correction, sim, colours, a, out float ar, out float ag, out float ab);
        Seen(correction, sim, colours, b, out float br, out float bg, out float bb);
        return Mathf.Sqrt((ar - br) * (ar - br) + (ag - bg) * (ag - bg) + (ab - bb) * (ab - bb));
    }

    private static void Measure(float[] correction, float[] sim, float[] colours,
                                List<int> pairA, List<int> pairB,
                                out float worst, out float mean)
    {
        worst = float.MaxValue;
        float total = 0f;

        for (int i = 0; i < pairA.Count; i++)
        {
            float d = Separation(correction, sim, colours, pairA[i], pairB[i]);
            worst = Mathf.Min(worst, d);
            total += d;
        }

        mean = total / pairA.Count;
    }

    private string WorstPairs(float[] correction, float[] sim, float[] colours,
                              List<int> pairA, List<int> pairB, int howMany)
    {
        var scored = new List<(float d, int a, int b)>();
        for (int i = 0; i < pairA.Count; i++)
        { scored.Add((Separation(correction, sim, colours, pairA[i], pairB[i]), pairA[i], pairB[i])); }

        scored.Sort((x, y) => x.d.CompareTo(y.d));

        var sb = new StringBuilder("  still hardest to tell apart:");

        for (int i = 0; i < Mathf.Min(howMany, scored.Count); i++)
        {
            sb.Append($"\n    {scored[i].d:F3}  {palette.entries[scored[i].a].name}" +
                      $" vs {palette.entries[scored[i].b].name}");
        }

        return sb.ToString();
    }

    /// <summary>
    /// The thing being maximised. A soft minimum over weighted separations, so the fit chases
    /// the worst pairs rather than nudging the average, minus penalties for straying too far
    /// from doing nothing and for pushing colours out of gamut.
    /// </summary>
    private float Score(float[] correction, float[] sim, float[] colours, int count,
                        List<int> pairA, List<int> pairB, List<float> pairWeight)
    {
        double sum = 0.0;
        for (int i = 0; i < pairA.Count; i++)
        {
            float d = Separation(correction, sim, colours, pairA[i], pairB[i]);
            // A pair that matters more is treated as if it were closer together.
            sum += Math.Exp(-palette.focus * (d / pairWeight[i]));
        }

        double score = -Math.Log(sum) / palette.focus;

        float fidelity = 0f;
        float[] identity = Identity();
        for (int i = 0; i < 9; i++)
        {
            float delta = correction[i] - identity[i];
            fidelity += delta * delta;
        }
        score -= palette.fidelityWeight * fidelity / 9f;

        float overflow = 0f;
        for (int i = 0; i < count; i++)
        {
            Apply(correction, colours, i, out float r, out float g, out float b);
            overflow += Over(r) + Over(g) + Over(b);
        }
        score -= palette.gamutWeight * overflow / count;

        return (float)score;
    }

    private static float Over(float v)
    {
        float o = Mathf.Max(0f, v - 1f) + Mathf.Max(0f, -v);
        return o * o;
    }

    private float[] Optimise(float[] sim, float[] colours, int count,
                             List<int> pairA, List<int> pairB, List<float> pairWeight)
    {
        var rng = new System.Random(12345);
        double[] identityParams = { 1, 0, 0, 1, 0, 0 };

        double[] best = null;
        double bestValue = double.MaxValue;

        Func<double[], double> cost = p =>
            -Score(BuildMatrix(p), sim, colours, count, pairA, pairB, pairWeight);

        for (int attempt = 0; attempt < palette.restarts; attempt++)
        {
            var start = (double[])identityParams.Clone();
            if (attempt > 0)
            {
                for (int i = 0; i < start.Length; i++)
                { start[i] += (rng.NextDouble() - 0.5) * 0.8; }
            }

            double[] result = NelderMead(cost, start, 4000);
            double value = cost(result);

            if (value < bestValue)
            {
                bestValue = value;
                best = result;
            }
        }

        return BuildMatrix(best);
    }

    /// <summary>
    /// Nelder-Mead simplex search. Derivative-free, which suits an objective full of clamps.
    /// </summary>
    private static double[] NelderMead(Func<double[], double> f, double[] start, int maxIterations)
    {
        int n = start.Length;
        var simplex = new double[n + 1][];
        var values = new double[n + 1];

        simplex[0] = (double[])start.Clone();
        for (int i = 0; i < n; i++)
        {
            var point = (double[])start.Clone();
            point[i] += Math.Abs(point[i]) > 1e-6 ? point[i] * 0.05 : 0.05;
            simplex[i + 1] = point;
        }
        for (int i = 0; i <= n; i++)
        { values[i] = f(simplex[i]); }

        for (int iteration = 0; iteration < maxIterations; iteration++)
        {
            Array.Sort(values, simplex);

            if (Math.Abs(values[n] - values[0]) < 1e-10)
                break;

            var centroid = new double[n];
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                { centroid[j] += simplex[i][j]; }
            }
            for (int j = 0; j < n; j++)
            { centroid[j] /= n; }

            double[] reflected = Step(centroid, simplex[n], 1.0);
            double fReflected = f(reflected);

            if (fReflected < values[0])
            {
                double[] expanded = Step(centroid, simplex[n], 2.0);
                double fExpanded = f(expanded);

                if (fExpanded < fReflected)
                { simplex[n] = expanded; values[n] = fExpanded; }
                else
                { simplex[n] = reflected; values[n] = fReflected; }
            }
            else if (fReflected < values[n - 1])
            {
                simplex[n] = reflected;
                values[n] = fReflected;
            }
            else
            {
                double[] contracted = Step(centroid, simplex[n], -0.5);
                double fContracted = f(contracted);

                if (fContracted < values[n])
                {
                    simplex[n] = contracted;
                    values[n] = fContracted;
                }
                else
                {
                    // Shrink everything toward the best point.
                    for (int i = 1; i <= n; i++)
                    {
                        for (int j = 0; j < n; j++)
                        { simplex[i][j] = simplex[0][j] + 0.5 * (simplex[i][j] - simplex[0][j]); }
                        values[i] = f(simplex[i]);
                    }
                }
            }
        }

        Array.Sort(values, simplex);
        return simplex[0];
    }

    /// <summary>centroid + t * (centroid - worst)</summary>
    private static double[] Step(double[] centroid, double[] worst, double t)
    {
        var result = new double[centroid.Length];
        for (int i = 0; i < centroid.Length; i++)
        { result[i] = centroid[i] + t * (centroid[i] - worst[i]); }
        return result;
    }
}
