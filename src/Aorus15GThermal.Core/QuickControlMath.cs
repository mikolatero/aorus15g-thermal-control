namespace Aorus15GThermal.Core;

public static class QuickControlMath
{
    public const int BrightnessStep = 10;
    public const int VolumeStep = 5;

    public static int ClampPercent(int value) => Math.Clamp(value, 0, 100);

    public static int Step(int current, int delta) => ClampPercent(current + delta);

    public static int PercentFromScalar(float scalar)
    {
        if (float.IsNaN(scalar)) return 0;
        return ClampPercent((int)Math.Round(scalar * 100f, MidpointRounding.AwayFromZero));
    }

    public static float ScalarFromPercent(int percent) => ClampPercent(percent) / 100f;
}
