namespace SpireWatch.Viewer;

internal sealed class OhSoundSequence
{
    internal const int ClipCount = 6;
    internal const int ClimaxIndex = ClipCount - 1;
    internal const int ClimaxDurationMs = 1120;

    private int _nextIndex;
    private ulong _generation;

    internal string ButtonLabel => IsClimaxPlaying ? "O" : "o";
    internal bool IsClimaxPlaying { get; private set; }
    internal ulong Generation => _generation;

    internal int TriggerLocal()
    {
        var played = _nextIndex;
        ApplyPlayed(played);
        return played;
    }

    internal bool ApplyRemote(int clipIndex)
    {
        if (clipIndex is < 0 or >= ClipCount)
        {
            return false;
        }
        ApplyPlayed(clipIndex);
        return true;
    }

    internal bool CompleteClimax(ulong generation)
    {
        if (!IsClimaxPlaying || generation != _generation)
        {
            return false;
        }
        IsClimaxPlaying = false;
        return true;
    }

    private void ApplyPlayed(int clipIndex)
    {
        _nextIndex = (clipIndex + 1) % ClipCount;
        _generation++;
        IsClimaxPlaying = clipIndex == ClimaxIndex;
    }
}
