using SekiroTool.Enums;
using SekiroTool.Interfaces;
using SekiroTool.Utilities;
using static SekiroTool.Memory.Offsets;

namespace SekiroTool.Memory;

/// <summary>
/// One hook in the poise-damage routine, shared by the player's Infinite Poise and the target's Freeze Poise. Both
/// would patch the same instruction, so a single code cave checks a flag for each and skips the routine when its
/// character (the player, or the locked-on target) takes poise damage.
/// </summary>
public class InfinitePoiseHook(IMemoryService memoryService, HookManager hookManager)
{
    private static nint Code => CodeCaveOffsets.Base + CodeCaveOffsets.InfinitePoise;

    public void SetPlayer(bool isEnabled) =>
        SetFlag(CodeCaveOffsets.InfinitePoisePlayerFlag, isEnabled);

    public void SetTarget(bool isEnabled) =>
        SetFlag(CodeCaveOffsets.InfinitePoiseTargetFlag, isEnabled);

    private void SetFlag(int flagOffset, bool isEnabled)
    {
        memoryService.Write(CodeCaveOffsets.Base + flagOffset, isEnabled);

        bool anyEnabled = memoryService.Read<bool>(CodeCaveOffsets.Base + CodeCaveOffsets.InfinitePoisePlayerFlag)
                          || memoryService.Read<bool>(CodeCaveOffsets.Base + CodeCaveOffsets.InfinitePoiseTargetFlag);

        if (anyEnabled && !hookManager.IsHookInstalled(Code)) Install();
        else if (!anyEnabled) hookManager.UninstallHook(Code);
    }

    private void Install()
    {
        var code = Code;
        var hookLoc = Hooks.InfinitePoise;
        var skipLoc = hookLoc + 0x429; // the routine's epilogue
        var bytes = AsmLoader.GetAsmBytes(AsmScript.InfinitePoise);

        AsmHelper.WriteRelativeOffsets(bytes, [
            (code + 0x0, CodeCaveOffsets.Base + CodeCaveOffsets.InfinitePoisePlayerFlag, 7, 0x0 + 2),
            (code + 0xA, WorldChrMan.Base, 7, 0xA + 3),
            (code + 0x1D, skipLoc, 6, 0x1D + 2),
            (code + 0x23, CodeCaveOffsets.Base + CodeCaveOffsets.InfinitePoiseTargetFlag, 7, 0x23 + 2),
            (code + 0x2D, CodeCaveOffsets.Base + CodeCaveOffsets.LockedTarget, 7, 0x2D + 3),
            (code + 0x39, skipLoc, 6, 0x39 + 2),
            (code + 0x47, hookLoc + 8, 5, 0x47 + 1)
        ]);

        memoryService.WriteBytes(code, bytes);
        hookManager.InstallHook(code, hookLoc, [0x4C, 0x89, 0xBC, 0x24, 0xA0, 0x00, 0x00, 0x00]);
    }
}
