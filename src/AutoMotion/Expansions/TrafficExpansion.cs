using System;
using System.Collections.Generic;
using System.Linq;
using AutoMotion.Models;

namespace AutoMotion.Expansions
{
    /// <summary>
    /// Otomatik Trafik Eklentisi - açıkken ekran kenarlarından periyodik olarak
    /// yeni araçlar belirir. Kapatılınca kendi eklediği araçları temizler.
    /// </summary>
    public class TrafficExpansion : Expansion
    {
        private readonly List<Vehicle> spawnedVehicles = new();
        private readonly Random random = new();
        private DateTime lastSpawnAt;

        // Not: eskiden "300 kare" (60fps varsayımıyla ~5sn) olarak sayılıyordu - oyun döngüsü artık
        // 144 FPS'e çıkarıldığından bu kare sayısı gerçek zamanı yanlış temsil ederdi (trafik ~2.4x
        // hızlı türerdi). Gerçek geçen süreye göre çalışarak kare hızından bağımsız hale getirildi.
        private static readonly TimeSpan SpawnInterval = TimeSpan.FromSeconds(5);
        private const int MaxTrafficVehicles = 6;
        // Yalnızca görseli kayıtlı tipler: görselsiz tipler (bisiklet) kare olarak çiziliyordu.
        private static readonly string[] TrafficTypes = { "car", "truck", "bus", "motorcycle" };

        public TrafficExpansion()
            : base("traffic", "🚦 Otomatik Trafik", "Ekran kenarlarından periyodik olarak yeni araçlar belirir", "🚦")
        {
        }

        protected override void OnEnable(GameCore gameCore)
        {
            lastSpawnAt = DateTime.Now;
        }

        protected override void OnDisable(GameCore gameCore)
        {
            foreach (var vehicle in spawnedVehicles)
                gameCore.RemoveAutoMotion(vehicle);
            spawnedVehicles.Clear();
        }

        protected override void OnUpdate(GameCore gameCore, int gameTime, double canvasWidth, double canvasHeight)
        {
            spawnedVehicles.RemoveAll(v => v.IsDestroyed || !gameCore.AutoMotions.Contains(v));

            if (spawnedVehicles.Count >= MaxTrafficVehicles) return;
            var now = DateTime.Now;
            if (now - lastSpawnAt < SpawnInterval) return;

            lastSpawnAt = now;
            SpawnTrafficVehicle(gameCore, canvasWidth, canvasHeight);
        }

        private void SpawnTrafficVehicle(GameCore gameCore, double canvasWidth, double canvasHeight)
        {
            if (canvasWidth <= 0 || canvasHeight <= 0) return;

            var type = TrafficTypes[random.Next(TrafficTypes.Length)];

            // Trafik zeminde, sol ya da sağ kenardan içeri doğru akar. Eskiden üst kenarda ya da
            // rastgele bir noktada belirip yere düşüyor, yönü de rastgele kalıyordu. Giriş noktası
            // doluysa (başka araç oradaysa) bu tur atlanır, araçlar üst üste doğmaz.
            bool fromLeft = random.Next(2) == 0;
            double x = fromLeft ? 0 : canvasWidth;
            double y = canvasHeight;
            if (gameCore.AutoMotions.Any(v => !v.IsDestroyed && Math.Abs(v.X - x) < 160 && canvasHeight - v.Y < 220))
                return;

            // Marka seçilmezse görsel bulunmaz ve araç kare olarak çizilir; her trafik aracına
            // o tipin kayıtlı markalarından biri verilir.
            var brands = VehicleVisuals.BrandsFor(type);
            string brand = brands.Count > 0 ? brands[random.Next(brands.Count)] : "";

            var vehicle = new Vehicle(x, y, type, brand);
            vehicle.HeadInto(fromLeft ? 1 : -1);
            gameCore.AddAutoMotion(vehicle);
            spawnedVehicles.Add(vehicle);
        }
    }
}
