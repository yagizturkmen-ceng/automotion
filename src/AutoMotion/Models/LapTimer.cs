using System;
using System.Collections.Generic;

namespace AutoMotion.Models
{
    /// <summary>Tur kaydındaki tek bir nokta: turun başından beri geçen süre ve konum.</summary>
    public class GhostSample
    {
        public double T { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public bool FacingLeft { get; set; }
    }

    /// <summary>En iyi tur: süre, hayalet aracın görseli/boyutu ve konum kaydı.</summary>
    public class BestLap
    {
        public double Seconds { get; set; }
        public string ImagePath { get; set; } = "";
        public double DisplayWidth { get; set; }
        public double DisplayHeight { get; set; }
        public double VehicleHeight { get; set; }
        public List<GhostSample> Samples { get; set; } = new();
    }

    /// <summary>
    /// Zamana karşı tur (saf mantık, testli). Tur, başlangıç çizgisinden en az <see cref="MinLapDistance"/>
    /// uzaklaşıp yeniden çizgiye dönünce biter; sayaç hemen bir sonraki tur için sıfırlanır.
    /// </summary>
    public class LapTimer
    {
        public const double MinLapDistance = 400;
        public const double LineRadius = 30;
        public const double SampleInterval = 0.05;

        public bool Running { get; private set; }
        public double StartX { get; private set; }
        public double Elapsed { get; private set; }
        public List<GhostSample> Samples { get; private set; } = new();

        private double farthest;
        private double nextSampleAt;

        public void Start(double x)
        {
            Running = true;
            StartX = x;
            ResetLap();
        }

        public void Stop() => Running = false;

        /// <summary>Her karede çağrılır. Bu karede tur bittiyse tamamlanan turun süresini ve kaydını döndürür.</summary>
        public (double Seconds, List<GhostSample> Samples)? Tick(double dtSeconds, double x, double y, bool facingLeft)
        {
            if (!Running || dtSeconds <= 0) return null;
            Elapsed += dtSeconds;
            if (Elapsed >= nextSampleAt)
            {
                Samples.Add(new GhostSample { T = Elapsed, X = x, Y = y, FacingLeft = facingLeft });
                nextSampleAt = Elapsed + SampleInterval;
            }

            double distance = Math.Abs(x - StartX);
            farthest = Math.Max(farthest, distance);
            if (farthest < MinLapDistance || distance > LineRadius) return null;

            var finished = (Elapsed, Samples);
            ResetLap();
            return finished;
        }

        private void ResetLap()
        {
            Elapsed = 0;
            farthest = 0;
            nextSampleAt = 0;
            Samples = new List<GhostSample>();
        }

        /// <summary>Kayıttaki iki nokta arasında doğrusal ara değer; kayıt bittiyse son nokta.</summary>
        public static GhostSample SampleAt(IReadOnlyList<GhostSample> samples, double t)
        {
            if (samples == null || samples.Count == 0) return null;
            if (t <= samples[0].T) return samples[0];
            for (int i = 1; i < samples.Count; i++)
            {
                var b = samples[i];
                if (t > b.T) continue;
                var a = samples[i - 1];
                double k = b.T > a.T ? (t - a.T) / (b.T - a.T) : 1;
                return new GhostSample { T = t, X = a.X + (b.X - a.X) * k, Y = a.Y + (b.Y - a.Y) * k, FacingLeft = b.FacingLeft };
            }
            return samples[^1];
        }

        public static string Format(double seconds)
        {
            var span = TimeSpan.FromSeconds(Math.Max(0, seconds));
            return $"{(int)span.TotalMinutes}:{span.Seconds:00}.{span.Milliseconds / 10:00}";
        }
    }
}
