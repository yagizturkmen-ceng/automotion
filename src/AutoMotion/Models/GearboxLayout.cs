using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace AutoMotion.Models
{
    /// <summary>Vites topuzunun bir yuvadaki konumu (topuz kutusunun sol-üst köşesi).</summary>
    public readonly record struct GearSlot(double X, double Y, int Column);

    /// <summary>
    /// Vites kutusunun geometrisi: her vitesin yuvası, kulvarları, kolun dönme noktası ve yuva çizgisi.
    /// Çizimden bağımsız saf hesap olduğundan testlidir; pencere tarafı yalnızca bunu çizer.
    ///
    /// Düzenler gerçek kumandalara göre:
    /// - H düzeni (otomobil, kamyon/otobüs, traktör): tek vitesler üstte, çiftler altta; R en solda üstte.
    /// - Ayak pedalı (motosiklet): tek kulvar, alttan 1-N-2-3-4-5-6.
    /// - Döner kol (bisiklet): tek kulvar, 1-N-2-3.
    /// - Kademeli gaz kolu (lokomotif) ve kolektif (helikopter): tek kulvar, alttan R-N-1..son.
    /// </summary>
    public sealed class GearboxLayout
    {
        public const double KnobSize = 26;
        /// <summary>N yuvasının kulvar değiştirme sayılmaması için özel kulvar numarası.</summary>
        public const int NeutralColumn = -99;

        public GearboxStyle Style { get; private init; }
        public int TopGear { get; private init; }
        public bool IsSingleLane { get; private init; }
        public double CanvasWidth { get; private init; }
        public double CanvasHeight { get; private init; }
        public IReadOnlyDictionary<int, GearSlot> Slots { get; private init; }
        public IReadOnlyDictionary<int, double> ColumnX { get; private init; }
        public double NeutralY { get; private init; }
        public double LaneTopY { get; private init; }
        public double LaneBottomY { get; private init; }
        /// <summary>Kolun sabit dönme noktası (mil yatağı / pedal mili), tuval koordinatı.</summary>
        public double PivotX { get; private init; }
        public double PivotY { get; private init; }
        /// <summary>Yuva çizgisinin Path mini-dili karşılığı (kültürden bağımsız).</summary>
        public string TrackPathData { get; private init; } = "";

        /// <summary>Vitesleri küçükten büyüğe sıralı verir: R, N, 1, 2 ... (Q/E ile sırayla geçiş için).</summary>
        public IReadOnlyList<int> OrderedGears => Slots.Keys.OrderBy(g => g).ToList();

        public static GearboxStyle StyleFor(string vehicleType) => Drivetrain.For(vehicleType).Style;

        public static GearboxLayout Build(GearboxStyle style, int topGear, double canvasWidth = 155, double canvasHeight = 150)
        {
            topGear = Math.Max(1, topGear);
            return style switch
            {
                GearboxStyle.FootShift or GearboxStyle.GripShift => BuildSequential(style, topGear, canvasWidth, canvasHeight),
                GearboxStyle.ThrottleNotch or GearboxStyle.Collective => BuildNotch(style, topGear, canvasWidth, canvasHeight),
                _ => BuildH(style, topGear, canvasWidth, canvasHeight)
            };
        }

        private static string Inv(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        private static GearboxLayout BuildH(GearboxStyle style, int topGear, double w, double h)
        {
            var slots = new Dictionary<int, GearSlot>();
            var columns = new Dictionary<int, double>();
            int gearColumns = (topGear + 1) / 2;
            int totalColumns = gearColumns + 1; // + R kulvarı
            double spacing = Math.Min(30, (w - KnobSize - 10) / Math.Max(1, totalColumns - 1));
            double firstX = (w - KnobSize - spacing * (totalColumns - 1)) / 2;
            // Ağır araçlarda kol uzun, yuva daha geniş adımlıdır.
            double topY = 6;
            double bottomY = style == GearboxStyle.Manual ? 100 : 104;
            double midY = (topY + bottomY) / 2;
            double ColX(int col) => firstX + col * spacing;

            var path = new StringBuilder();
            // R: en solda, yalnızca üstte (kilit halkası çekilerek girilen yuva).
            slots[-1] = new GearSlot(ColX(0), topY, 0);
            columns[0] = ColX(0);
            path.Append($"M{Inv(ColX(0) + 13)},{Inv(topY + 13)} L{Inv(ColX(0) + 13)},{Inv(midY + 13)} ");

            for (int g = 1; g <= topGear; g++)
            {
                int col = (g - 1) / 2 + 1;
                bool top = g % 2 == 1;
                slots[g] = new GearSlot(ColX(col), top ? topY : bottomY, col);
                columns[col] = ColX(col);
            }
            for (int col = 1; col <= gearColumns; col++)
            {
                bool hasBottom = col * 2 <= topGear;
                double endY = hasBottom ? bottomY : midY;
                path.Append($"M{Inv(ColX(col) + 13)},{Inv(topY + 13)} L{Inv(ColX(col) + 13)},{Inv(endY + 13)} ");
            }
            // Nötr kanalı: tüm kulvarları ortadan birleştirir.
            path.Append($"M{Inv(ColX(0) + 13)},{Inv(midY + 13)} L{Inv(ColX(gearColumns) + 13)},{Inv(midY + 13)}");

            double nX = (ColX(1) + ColX(gearColumns)) / 2;
            slots[0] = new GearSlot(nX, midY, NeutralColumn);

            return new GearboxLayout
            {
                Style = style, TopGear = topGear, IsSingleLane = false, CanvasWidth = w, CanvasHeight = h,
                Slots = slots, ColumnX = columns, NeutralY = midY, LaneTopY = topY, LaneBottomY = bottomY,
                PivotX = w / 2, PivotY = h - 8, TrackPathData = path.ToString()
            };
        }

        private static GearboxLayout BuildSequential(GearboxStyle style, int topGear, double w, double h)
        {
            var slots = new Dictionary<int, GearSlot>();
            double x = style == GearboxStyle.FootShift ? 30 : 34;
            double count = topGear + 1; // N dahil
            double spacing = Math.Min(20, (h - KnobSize - 12) / Math.Max(1, count - 1));
            double bottomY = (h - KnobSize + spacing * (count - 1)) / 2;
            double Y(int slot) => bottomY - slot * spacing; // 0 = 1. vites, 1 = N, 2 = 2. vites ...

            slots[1] = new GearSlot(x, Y(0), 0);
            slots[0] = new GearSlot(x, Y(1), 0);
            for (int g = 2; g <= topGear; g++) slots[g] = new GearSlot(x, Y(g), 0);

            return new GearboxLayout
            {
                Style = style, TopGear = topGear, IsSingleLane = true, CanvasWidth = w, CanvasHeight = h,
                Slots = slots, ColumnX = new Dictionary<int, double> { [0] = x },
                NeutralY = Y(1), LaneTopY = Y(topGear), LaneBottomY = Y(0),
                // Pedal/kol mili sağda: kol yatay bir manivela gibi yukarı-aşağı döner.
                PivotX = w - 22, PivotY = (Y(0) + Y(topGear)) / 2 + 13,
                TrackPathData = $"M{Inv(x + 13)},{Inv(Y(0) + 13)} L{Inv(x + 13)},{Inv(Y(topGear) + 13)}"
            };
        }

        private static GearboxLayout BuildNotch(GearboxStyle style, int topGear, double w, double h)
        {
            var slots = new Dictionary<int, GearSlot>();
            double x = 30;
            double count = topGear + 2; // R ve N dahil
            double spacing = Math.Min(22, (h - KnobSize - 12) / Math.Max(1, count - 1));
            double bottomY = (h - KnobSize + spacing * (count - 1)) / 2;
            double Y(int slot) => bottomY - slot * spacing; // 0 = R, 1 = N, 2 = 1. kademe ...

            slots[-1] = new GearSlot(x, Y(0), 0);
            slots[0] = new GearSlot(x, Y(1), 0);
            for (int g = 1; g <= topGear; g++) slots[g] = new GearSlot(x, Y(g + 1), 0);

            return new GearboxLayout
            {
                Style = style, TopGear = topGear, IsSingleLane = true, CanvasWidth = w, CanvasHeight = h,
                Slots = slots, ColumnX = new Dictionary<int, double> { [0] = x },
                NeutralY = Y(1), LaneTopY = Y(topGear + 1), LaneBottomY = Y(0),
                PivotX = w - 26, PivotY = h - 10,
                TrackPathData = $"M{Inv(x + 13)},{Inv(Y(0) + 13)} L{Inv(x + 13)},{Inv(Y(topGear + 1) + 13)}"
            };
        }

        /// <summary>Bir kulvarda topuzun gidebileceği dikey aralık (N hizası dahil).</summary>
        public (double Top, double Bottom) LaneRange(int column)
        {
            if (IsSingleLane) return (LaneTopY, LaneBottomY);
            double top = NeutralY, bottom = NeutralY;
            foreach (var s in Slots.Values)
            {
                if (s.Column != column) continue;
                top = Math.Min(top, s.Y);
                bottom = Math.Max(bottom, s.Y);
            }
            return (top, bottom);
        }

        /// <summary>Bir sonraki/önceki vites (Q/E tuşları). Uçlarda yerinde kalır.</summary>
        public int Step(int currentGear, int direction)
        {
            var order = OrderedGears;
            int i = -1;
            for (int k = 0; k < order.Count; k++) if (order[k] == currentGear) { i = k; break; }
            if (i < 0) return currentGear;
            int next = Math.Clamp(i + Math.Sign(direction), 0, order.Count - 1);
            return order[next];
        }

        /// <summary>Verilen topuz konumuna en yakın vites (sürükleme bırakılınca kilitlenir).</summary>
        public int NearestGear(double knobX, double knobY)
        {
            int best = 0;
            double bestDist = double.MaxValue;
            foreach (var (g, s) in Slots)
            {
                double d = (s.X - knobX) * (s.X - knobX) + (s.Y - knobY) * (s.Y - knobY);
                if (d < bestDist) { bestDist = d; best = g; }
            }
            return best;
        }
    }
}
