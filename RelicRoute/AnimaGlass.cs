using System.Runtime.InteropServices;
using Dalamud.Plugin.Services;

namespace RelicRoute;

// The aetheric density behind the runes of the anima glass. The game keeps it up to date from login on, so reading it is enough.
internal static class AnimaGlass
{
    // The quest script function GetAnimaWeapon7EnhancePoint.
    private const string Script = "48 83 EC 58 48 8B D1 48 8D 4C 24 ?? E8 ?? ?? ?? ?? 48 8D 0D ?? ?? ?? ?? E8 ?? ?? ?? ?? 48 8B 4C 24 ?? 8B D0 E8 ?? ?? ?? ?? 48 8D 4C 24 ?? E8 ?? ?? ?? ?? B8 01 00 00 00";
    private const int DataOffset = 20;
    private const int GetterOffset = 25;
    private const int RelativeSize = sizeof(int);

    // movzx eax, word ptr [rcx + offset]; ret
    private static readonly byte[] GetterStart = [0x0F, 0xB7, 0x41];
    private const byte GetterEnd = 0xC3;

    private static nint address;

    public static int? Density => address == 0 ? null : (ushort)Marshal.ReadInt16(address);

    // Every address is checked to be inside the game's own file, so a patch that moves things turns this off instead of reading somewhere else.
    public static void Find(ISigScanner scanner)
    {
        address = 0;
        if (!scanner.TryScanText(Script, out var script))
        {
            Diagnostics.Event("anima glass: function not found, density is only counted");
            return;
        }

        var data = Follow(script + DataOffset);
        var getter = Follow(script + GetterOffset);
        if (!IsInGame(scanner, getter) || !IsInGame(scanner, data))
            return;

        var code = new byte[GetterStart.Length + 2];
        Marshal.Copy(getter, code, 0, code.Length);
        if (!code.AsSpan().StartsWith(GetterStart) || code[^1] != GetterEnd)
        {
            Diagnostics.Event($"anima glass: unexpected code {Convert.ToHexString(code)}, density is only counted");
            return;
        }

        address = data + code[GetterStart.Length];
        Diagnostics.Event($"anima glass found, density now {Density}");
    }

    private static nint Follow(nint relative) => relative + RelativeSize + Marshal.ReadInt32(relative);

    private static bool IsInGame(ISigScanner scanner, nint target)
    {
        var start = scanner.Module.BaseAddress;
        var last = start + scanner.Module.ModuleMemorySize - byte.MaxValue - RelativeSize;
        return target >= start && target <= last;
    }
}
