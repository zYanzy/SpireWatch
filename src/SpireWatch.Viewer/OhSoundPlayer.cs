using System.Reflection;
using System.Runtime.InteropServices;

namespace SpireWatch.Viewer;

internal sealed class OhSoundPlayer : IDisposable
{
    private const uint SndAsync = 0x0001;
    private const uint SndNoDefault = 0x0002;
    private const uint SndMemory = 0x0004;

    private static readonly string[] ResourceNames =
    [
        "SpireWatch.Viewer.Oh.01_oh.wav",
        "SpireWatch.Viewer.Oh.02_oh.wav",
        "SpireWatch.Viewer.Oh.03_oh.wav",
        "SpireWatch.Viewer.Oh.04_oh.wav",
        "SpireWatch.Viewer.Oh.05_oh_short.wav",
        "SpireWatch.Viewer.Oh.06_woooo.wav",
    ];

    private readonly GCHandle[] _handles = new GCHandle[ResourceNames.Length];
    private bool _disposed;

    internal OhSoundPlayer()
    {
        var assembly = Assembly.GetExecutingAssembly();
        for (var i = 0; i < ResourceNames.Length; i++)
        {
            using var stream = assembly.GetManifestResourceStream(ResourceNames[i])
                ?? throw new InvalidOperationException($"Missing embedded audio resource: {ResourceNames[i]}");
            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            _handles[i] = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        }
    }

    internal void Play(int clipIndex)
    {
        if (_disposed || clipIndex < 0 || clipIndex >= ResourceNames.Length || !_handles[clipIndex].IsAllocated)
        {
            return;
        }
        PlaySound(_handles[clipIndex].AddrOfPinnedObject(), 0, SndMemory | SndAsync | SndNoDefault);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        PlaySound(0, 0, 0);
        for (var i = 0; i < _handles.Length; i++)
        {
            if (_handles[i].IsAllocated)
            {
                _handles[i].Free();
            }
        }
    }

    [DllImport("winmm.dll", EntryPoint = "PlaySoundW", SetLastError = false)]
    private static extern bool PlaySound(nint pszSound, nint hmod, uint fdwSound);
}
