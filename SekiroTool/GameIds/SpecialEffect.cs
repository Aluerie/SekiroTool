namespace SekiroTool.GameIds;

public static class SpecialEffect
{
    public const int Gachiin = 3441;
    // Ritual Confetti applies 3451-3454 together; all of them are needed for the full buff.
    public static readonly int[] ConfettiEffects = [3451, 3452, 3453, 3454];
    // The idol's Rest option applies this: a short lead-in that turns into the 1.9 s fade to black (132).
    public const int IdolRestFade = 131;
}