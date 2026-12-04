using System;
using System.Collections.Generic;
using System.Linq;

namespace WindowsBuddy.Extras.AiModels;

/// <summary>Why a recording ended.</summary>
public enum RecordingEnd
{
    None,
    /// <summary>The speaker paused after speaking: the normal end.</summary>
    Silence,
    /// <summary>The maximum window ran out while speech was still going.</summary>
    Timeout,
    /// <summary>Nothing loud enough was heard before the no-speech limit.</summary>
    NoSpeech,
}

/// <summary>
/// End-of-speech detection for the microphone. Feed one chunk's loudness (RMS, 0 to 1) every 100 ms. The first 300 ms
/// set the noise floor. Recording ends after about 0.8 s of quiet that follows at least 0.3 s of speech, which is why a
/// two-second question no longer waits out a fixed window. Pure logic, so it is unit-tested with synthetic levels.
/// </summary>
public sealed class SpeechEndpointer
{
    public const int ChunkMs = 100;
    private const int CalibrationChunks = 3;
    private const double MinThreshold = 0.012;

    private readonly int _silenceMs;
    private readonly int _minSpeechMs;
    private readonly int _maxMs;
    private readonly int _noSpeechMs;
    private readonly List<double> _calibration = new();
    private double _threshold;
    private int _elapsedMs;
    private int _speechMs;
    private int _trailingSilenceMs;
    private bool _speaking;

    public SpeechEndpointer(int silenceMs = 800, int minSpeechMs = 300, int maxMs = 8000, int noSpeechMs = 4000)
    {
        _silenceMs = silenceMs;
        _minSpeechMs = minSpeechMs;
        _maxMs = maxMs;
        _noSpeechMs = Math.Min(noSpeechMs, maxMs);
    }

    public RecordingEnd Reason { get; private set; } = RecordingEnd.None;

    public int ElapsedMs => _elapsedMs;

    public int SpeechMs => _speechMs;

    /// <summary>Processes one chunk. Returns true when the recording should stop.</summary>
    public bool Feed(double rms)
    {
        if (Reason != RecordingEnd.None) return true;
        _elapsedMs += ChunkMs;

        if (_calibration.Count < CalibrationChunks)
        {
            _calibration.Add(rms);
            if (_calibration.Count == CalibrationChunks)
            {
                _threshold = Math.Max(MinThreshold, _calibration.Average() * 4.0);
            }
            return Finish(false);
        }

        if (rms >= _threshold)
        {
            _speaking = true;
            _speechMs += ChunkMs;
            _trailingSilenceMs = 0;
        }
        else if (_speaking)
        {
            _trailingSilenceMs += ChunkMs;
            if (_trailingSilenceMs >= _silenceMs)
            {
                if (_speechMs >= _minSpeechMs)
                {
                    Reason = RecordingEnd.Silence;
                    return true;
                }
                // A click or a cough, not a sentence: forget it and keep listening.
                _speaking = false;
                _speechMs = 0;
                _trailingSilenceMs = 0;
            }
        }

        return Finish(_speaking);
    }

    private bool Finish(bool speaking)
    {
        if (_elapsedMs >= _maxMs)
        {
            Reason = speaking ? RecordingEnd.Timeout : RecordingEnd.NoSpeech;
            return true;
        }
        if (!speaking && _elapsedMs >= _noSpeechMs)
        {
            Reason = RecordingEnd.NoSpeech;
            return true;
        }
        return false;
    }
}
