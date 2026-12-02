using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;

namespace AmazingBricks
{
    /// <summary>Result of a <see cref="PerformanceProbe"/> session.</summary>
    public struct PerformanceReport
    {
        public string platform;
        public string device;
        public bool developmentBuild;
        public float durationSeconds;
        public int frames;
        public int gameplayFrames;
        public float avgFrameMs, p50FrameMs, p95FrameMs, p99FrameMs, maxFrameMs;
        public int framesOver25Ms;
        public float avgFps;
        public long gameplayGcAllocBytes;
        public int gameplayFramesWithGcAlloc;
        public bool gcAllocCounterAvailable;
        public int gcCollections;
        public long monoUsedStart, monoUsedEnd, monoUsedPeak;
        public int runs, bestScore;
        public long totalScore;
        public int gatesSpawned, gateObjectsCreated, gatesRecycled, patternFallbacks;
    }

    /// <summary>
    /// Allocation-free frame-time and GC sampler used by the soak test and by profiling builds
    /// (<c>-autoplay -soakSeconds 120 -perfReport path.md</c>). Uses ProfilerRecorder counters where available.
    /// </summary>
    public class PerformanceProbe : MonoBehaviour
    {
        private const int MaxSamples = 120 * 300;

        private readonly float[] _frameMs = new float[MaxSamples];
        private int _count;
        private int _gameplayFrames;
        private long _gcBytes;
        private int _gcFrames;
        private float _elapsed;
        private float _duration;
        private bool _running;
        private bool _quitWhenDone;
        private string _reportPath;
        private int _gcStart;
        private long _monoStart, _monoPeak;
        private int _createdStart, _recycledStart;
        private GameManager _gm;
        private AutoPilot _bot;
        private ProfilerRecorder _gcAllocRecorder;
        private int _warmupFrames;

        public bool IsRunning => _running;
        public bool IsFinished { get; private set; }
        public PerformanceReport Report { get; private set; }

        public void Begin(GameManager gm, AutoPilot bot, float seconds, string reportPath = null, bool quitWhenDone = false)
        {
            _gm = gm;
            _bot = bot;
            _duration = Mathf.Max(1f, seconds);
            _reportPath = reportPath;
            _quitWhenDone = quitWhenDone;
            _count = 0;
            _gameplayFrames = 0;
            _gcBytes = 0;
            _gcFrames = 0;
            _elapsed = 0f;
            _warmupFrames = 30;
            _gcStart = System.GC.CollectionCount(0);
            _monoStart = Profiler.GetMonoUsedSizeLong();
            _monoPeak = _monoStart;
            ObstacleSpawner sp = gm != null && gm.ObstacleManager != null ? gm.ObstacleManager.Spawner : null;
            _createdStart = sp != null ? sp.TotalCreated : 0;
            _recycledStart = gm != null && gm.ObstacleManager != null ? gm.ObstacleManager.RecycledCount : 0;
            _gcAllocRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            _running = true;
            IsFinished = false;
        }

        private void Update()
        {
            if (!_running) return;
            float dt = Time.unscaledDeltaTime;

            // Skip the first frames (scene load / shader warm-up) so they don't skew the steady-state numbers.
            if (_warmupFrames > 0) { _warmupFrames--; return; }

            _elapsed += dt;
            if (_count < MaxSamples) _frameMs[_count++] = dt * 1000f;

            bool playing = _gm != null && _gm.StateManager != null && _gm.StateManager.IsPlaying;
            if (playing)
            {
                _gameplayFrames++;
                if (_gcAllocRecorder.Valid)
                {
                    long b = _gcAllocRecorder.LastValue;
                    if (b > 0) { _gcBytes += b; _gcFrames++; }
                }
            }

            long mono = Profiler.GetMonoUsedSizeLong();
            if (mono > _monoPeak) _monoPeak = mono;

            if (_elapsed >= _duration) Finish();
        }

        public void Finish()
        {
            if (!_running) return;
            _running = false;
            IsFinished = true;

            float[] sorted = new float[_count];
            System.Array.Copy(_frameMs, sorted, _count);
            System.Array.Sort(sorted);
            double sum = 0;
            int over = 0;
            for (int i = 0; i < _count; i++) { sum += sorted[i]; if (sorted[i] > 25f) over++; }

            ObstacleManager om = _gm != null ? _gm.ObstacleManager : null;
            ObstacleSpawner sp = om != null ? om.Spawner : null;

            PerformanceReport r = new PerformanceReport
            {
                platform = Application.platform.ToString(),
                device = $"{SystemInfo.deviceModel} | {SystemInfo.processorType} | {SystemInfo.graphicsDeviceName}",
                developmentBuild = Debug.isDebugBuild,
                durationSeconds = _elapsed,
                frames = _count,
                gameplayFrames = _gameplayFrames,
                avgFrameMs = _count > 0 ? (float)(sum / _count) : 0f,
                p50FrameMs = Percentile(sorted, 0.50f),
                p95FrameMs = Percentile(sorted, 0.95f),
                p99FrameMs = Percentile(sorted, 0.99f),
                maxFrameMs = _count > 0 ? sorted[_count - 1] : 0f,
                framesOver25Ms = over,
                avgFps = sum > 0 ? (float)(_count / (sum / 1000.0)) : 0f,
                gameplayGcAllocBytes = _gcBytes,
                gameplayFramesWithGcAlloc = _gcFrames,
                gcAllocCounterAvailable = _gcAllocRecorder.Valid,
                gcCollections = System.GC.CollectionCount(0) - _gcStart,
                monoUsedStart = _monoStart,
                monoUsedEnd = Profiler.GetMonoUsedSizeLong(),
                monoUsedPeak = _monoPeak,
                runs = _bot != null ? _bot.RunsCompleted : 0,
                bestScore = _bot != null ? _bot.BestScoreSeen : 0,
                totalScore = _bot != null ? _bot.TotalScore : 0,
                gatesSpawned = sp != null ? sp.SpawnedGateCount : 0,
                gateObjectsCreated = sp != null ? sp.TotalCreated - _createdStart : 0,
                gatesRecycled = om != null ? om.RecycledCount - _recycledStart : 0,
                patternFallbacks = sp != null ? sp.FallbackCount : 0
            };
            Report = r;
            _gcAllocRecorder.Dispose();

            string text = ToMarkdown(r);
            Debug.Log("[PerformanceProbe]\n" + text);
            if (!string.IsNullOrEmpty(_reportPath))
            {
                try
                {
                    string dir = Path.GetDirectoryName(_reportPath);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    File.WriteAllText(_reportPath, text);
                }
                catch (System.Exception e) { Debug.LogWarning($"[PerformanceProbe] {e.Message}"); }
            }

            if (_quitWhenDone) Application.Quit();
        }

        private void OnDestroy()
        {
            if (_gcAllocRecorder.Valid) _gcAllocRecorder.Dispose();
        }

        private static float Percentile(float[] sorted, float p)
        {
            if (sorted.Length == 0) return 0f;
            int i = Mathf.Clamp(Mathf.CeilToInt(p * sorted.Length) - 1, 0, sorted.Length - 1);
            return sorted[i];
        }

        public static string ToMarkdown(in PerformanceReport r)
        {
            var sb = new StringBuilder();
            sb.AppendLine("| Metric | Value |");
            sb.AppendLine("|---|---|");
            sb.AppendLine($"| Platform | {r.platform} ({(r.developmentBuild ? "development" : "release")}) |");
            sb.AppendLine($"| Device | {r.device} |");
            sb.AppendLine($"| Duration | {r.durationSeconds:F1} s, {r.frames} frames ({r.gameplayFrames} in gameplay) |");
            sb.AppendLine($"| Average FPS | {r.avgFps:F1} |");
            sb.AppendLine($"| Frame time avg / p50 / p95 / p99 / max | {r.avgFrameMs:F2} / {r.p50FrameMs:F2} / {r.p95FrameMs:F2} / {r.p99FrameMs:F2} / {r.maxFrameMs:F2} ms |");
            sb.AppendLine($"| Frames > 25 ms | {r.framesOver25Ms} ({(r.frames > 0 ? 100f * r.framesOver25Ms / r.frames : 0f):F2} %) |");
            sb.AppendLine(r.gcAllocCounterAvailable
                ? $"| GC alloc during gameplay | {r.gameplayGcAllocBytes} B total, {r.gameplayFramesWithGcAlloc} of {r.gameplayFrames} frames allocated |"
                : "| GC alloc during gameplay | counter unavailable on this build type |");
            sb.AppendLine($"| GC collections (gen 0) | {r.gcCollections} |");
            sb.AppendLine($"| Managed heap start / end / peak | {r.monoUsedStart / 1024} / {r.monoUsedEnd / 1024} / {r.monoUsedPeak / 1024} KB |");
            sb.AppendLine($"| Runs / best / total score | {r.runs} / {r.bestScore} / {r.totalScore} |");
            sb.AppendLine($"| Gates spawned (last run) / gate objects created / recycled | {r.gatesSpawned} / {r.gateObjectsCreated} / {r.gatesRecycled} |");
            sb.AppendLine($"| Pattern validation fallbacks (last run) | {r.patternFallbacks} |");
            return sb.ToString();
        }
    }
}
