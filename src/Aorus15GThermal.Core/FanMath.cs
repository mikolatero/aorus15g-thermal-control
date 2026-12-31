namespace Aorus15GThermal.Core;

/// <summary>
/// Pure fan math and WMI call recipes derived from DeepFan.dll and the public
/// GB_WMIACPI interface used by the AORUS 15G YC.
/// </summary>
public static class FanMath
{
    public const int MinPercent = 30;
    public const int MaxPercent = 100;
    public const int PercentStep = 5;
    public const int RawMax = 229;
    public const int MinCurveTemp = 30;
    public const int MaxCurveTemp = 100;
    public const int MinCurvePoints = 2;
    public const int MaxCurvePoints = 8;
    public const int GuardHysteresis = 8;

    public static int ClampPercent(double percent)
    {
        var clamped = Math.Clamp(percent, MinPercent, MaxPercent);
        var steps = Math.Round(clamped / PercentStep, MidpointRounding.AwayFromZero) * PercentStep;
        return Math.Clamp((int)steps, MinPercent, MaxPercent);
    }

    /// <summary>
    /// ControlCenter computes the duty byte as 229 * percentage / 100 using
    /// integer truncation for 30..100 % in 5 % steps.
    /// </summary>
    public static int DutyFromPercent(int percent) => RawMax * ClampPercent(percent) / 100;

    public static List<CurvePoint> DefaultCurve() => new()
    {
        new CurvePoint(40, 30),
        new CurvePoint(55, 35),
        new CurvePoint(65, 45),
        new CurvePoint(72, 55),
        new CurvePoint(78, 65),
        new CurvePoint(83, 80),
        new CurvePoint(88, 95),
        new CurvePoint(93, 100)
    };

    public static List<CurvePoint> PresetCurve(string name) => name switch
    {
        "Silencio" => new()
        {
            new CurvePoint(45, 30), new CurvePoint(60, 35), new CurvePoint(72, 45),
            new CurvePoint(82, 60), new CurvePoint(89, 80), new CurvePoint(93, 100)
        },
        "Rendimiento" => new()
        {
            new CurvePoint(38, 40), new CurvePoint(50, 50), new CurvePoint(60, 65),
            new CurvePoint(70, 80), new CurvePoint(78, 95), new CurvePoint(85, 100)
        },
        _ => DefaultCurve()
    };

    public static int Interpolate(IEnumerable<CurvePoint> points, double temperature)
    {
        var curve = SanitizeCurve(points);
        if (temperature <= curve[0].Temperature) return curve[0].Percent;
        if (temperature >= curve[^1].Temperature) return curve[^1].Percent;

        for (var i = 0; i < curve.Count - 1; i++)
        {
            var a = curve[i];
            var b = curve[i + 1];
            if (temperature < a.Temperature || temperature > b.Temperature) continue;
            var span = Math.Max(1, b.Temperature - a.Temperature);
            var value = a.Percent + (b.Percent - a.Percent) * (temperature - a.Temperature) / span;
            return ClampPercent(value);
        }
        return curve[^1].Percent;
    }

    /// <summary>
    /// Produces a safe, ordered 2..8 point curve: temperatures are unique and
    /// increasing, and speed never decreases as temperature rises.
    /// </summary>
    public static List<CurvePoint> SanitizeCurve(IEnumerable<CurvePoint>? points)
    {
        List<CurvePoint> source;
        try
        {
            source = (points ?? Enumerable.Empty<CurvePoint>())
                .Where(p => p != null)
                .Select(p => new CurvePoint(
                    Math.Clamp(p.Temperature, MinCurveTemp, MaxCurveTemp),
                    ClampPercent(p.Percent)))
                .OrderBy(p => p.Temperature)
                .ThenBy(p => p.Percent)
                .ToList();
        }
        catch
        {
            return DefaultCurve();
        }

        // Merge duplicate temperatures, retaining the fastest point.
        var merged = new List<CurvePoint>();
        foreach (var point in source)
        {
            if (merged.Count > 0 && merged[^1].Temperature == point.Temperature)
            {
                if (point.Percent > merged[^1].Percent) merged[^1].Percent = point.Percent;
            }
            else
            {
                merged.Add(point);
            }
        }

        if (merged.Count < MinCurvePoints) return DefaultCurve();

        if (merged.Count > MaxCurvePoints)
        {
            var reduced = new List<CurvePoint>();
            for (var i = 0; i < MaxCurvePoints; i++)
            {
                var index = (int)Math.Round(i * (merged.Count - 1.0) / (MaxCurvePoints - 1.0));
                if (reduced.Count == 0 || merged[index].Temperature != reduced[^1].Temperature)
                    reduced.Add(merged[index].Clone());
            }
            // Duplicate temperatures can only appear at very dense inputs; use the default in that extreme case.
            if (reduced.Count < MinCurvePoints) return DefaultCurve();
            merged = reduced;
        }

        // Guarantee at least 1 °C of separation without leaving the [30, 100] range.
        for (var i = 1; i < merged.Count; i++)
        {
            if (merged[i].Temperature <= merged[i - 1].Temperature)
                merged[i].Temperature = merged[i - 1].Temperature + 1;
        }
        if (merged[^1].Temperature > MaxCurveTemp)
        {
            merged[^1].Temperature = MaxCurveTemp;
            for (var i = merged.Count - 2; i >= 0; i--)
            {
                if (merged[i].Temperature >= merged[i + 1].Temperature)
                    merged[i].Temperature = merged[i + 1].Temperature - 1;
            }
            if (merged[0].Temperature < MinCurveTemp) return DefaultCurve();
        }

        // Non-decreasing speed with temperature.
        for (var i = 1; i < merged.Count; i++)
        {
            if (merged[i].Percent < merged[i - 1].Percent)
                merged[i].Percent = merged[i - 1].Percent;
        }
        return merged;
    }

    public static List<FirmwareCall> BuildPlan(FanMode mode, int percent = 60)
    {
        var calls = new List<FirmwareCall>();

        void Add(string method, object? data = null, bool optional = false)
        {
            var args = new Dictionary<string, object>();
            if (data is not null) args["Data"] = data;
            calls.Add(new FirmwareCall { Method = method, Args = args, Optional = optional });
        }

        switch (mode)
        {
            case FanMode.Normal:
            case FanMode.Quiet:
            case FanMode.Gaming:
                Add("SetFixedFanStatus", 0);
                Add("SetStepFanStatus", 0);
                Add("SetAutoFanStatus", mode == FanMode.Gaming ? 1 : 0);
                Add("SetNvThermalTarget", mode == FanMode.Quiet ? 1 : 0, optional: true);
                break;

            case FanMode.Turbo:
            case FanMode.Fixed:
            case FanMode.CappedAuto:
            case FanMode.Curve:
            {
                var percentToUse = mode == FanMode.Turbo ? MaxPercent : ClampPercent(percent);
                var raw = DutyFromPercent(percentToUse);

                Add("SetAutoFanStatus", 0);
                Add("SetFixedFanStatus", 0);
                Add("SetStepFanStatus", 1);
                Add("SetNvThermalTarget", 0, optional: true);
                if (mode == FanMode.CappedAuto)
                {
                    Add("SetFanAdjustStatus", raw);
                }
                else
                {
                    Add("SetFixedFanStatus", 1);
                    Add("SetFixedFanSpeed", raw);
                    Add("SetGPUFanDuty", raw, optional: true);
                }
                break;
            }
        }
        return calls;
    }
}
