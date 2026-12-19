using AutoMotion.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;
using AutoMotion.Models;

namespace AutoMotion.Services
{
    /// <summary>
    /// Kayıtlı eklentileri yönetir: aç/kapat, her karede güncelle.
    /// Dış (DLL) eklentiler ayrıca işaretlenir; hata fırlatan bir dış eklenti oyunu düşürmez,
    /// kapatılır ve <see cref="PluginFailed"/> ile bildirilir.
    /// </summary>
    public class ExpansionManager
    {
        public List<Expansion> Expansions { get; } = new();

        private readonly HashSet<Expansion> external = new();

        /// <summary>Bir dış eklenti açılırken, kapanırken ya da güncellenirken hata fırlattı ve kapatıldı.</summary>
        public event Action<Expansion, Exception> PluginFailed;

        public void Register(Expansion expansion)
        {
            Expansions.Add(expansion);
        }

        /// <summary>Dış eklentiyi kaydeder. Aynı kimlikte bir eklenti zaten varsa eklemez ve false döner.</summary>
        public bool RegisterExternal(Expansion expansion)
        {
            if (expansion == null || string.IsNullOrWhiteSpace(expansion.Id)) return false;
            if (Expansions.Any(e => e.Id == expansion.Id)) return false;
            Expansions.Add(expansion);
            external.Add(expansion);
            return true;
        }

        public bool IsExternal(Expansion expansion) => external.Contains(expansion);

        /// <summary>Tüm dış eklentileri kapatıp listeden çıkarır (Ayarlar'dan kapatılınca).</summary>
        public void RemoveExternal(GameCore gameCore)
        {
            foreach (var expansion in external.ToList())
            {
                Guard(expansion, gameCore, () => expansion.Disable(gameCore));
                Expansions.Remove(expansion);
            }
            external.Clear();
        }

        public void ToggleExpansion(string id, GameCore gameCore)
        {
            var expansion = Expansions.FirstOrDefault(e => e.Id == id);
            if (expansion == null) return;

            if (expansion.IsEnabled)
                Guard(expansion, gameCore, () => expansion.Disable(gameCore));
            else
                Guard(expansion, gameCore, () => expansion.Enable(gameCore));
        }

        public void UpdateAll(GameCore gameCore, int gameTime, double canvasWidth, double canvasHeight)
        {
            foreach (var expansion in Expansions.ToList())
                Guard(expansion, gameCore, () => expansion.Tick(gameCore, gameTime, canvasWidth, canvasHeight));
        }

        private void Guard(Expansion expansion, GameCore gameCore, Action action)
        {
            if (!external.Contains(expansion))
            {
                action();
                return;
            }

            try
            {
                action();
            }
            catch (Exception ex)
            {
                try { expansion.Disable(gameCore); } catch (Exception caught) { ErrorLog.Write(caught, "ExpansionManager"); /* bozuk eklentinin kapanış hatası yutulur */ }
                PluginFailed?.Invoke(expansion, ex);
            }
        }
    }
}
