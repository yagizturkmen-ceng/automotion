using System;
using System.Collections.Generic;

namespace AutoMotion.Models
{
    /// <summary>
    /// Temel Item sınıfı
    /// </summary>
    public abstract class Item
    {
        public string ItemType { get; protected set; }
        // Ad ve açıklama her okunuşta sözlükten çözülür (dil değişince envanter listesi de
        // değişsin). Alt sınıflar yalnızca anahtarı ve Türkçe yedeği bildirir (bkz. SetText).
        private string nameKey = "", nameFallback = "", descKey = "", descFallback = "";
        private object[] descArgs = Array.Empty<object>();

        public string Name => Services.Loc.TOrDefault(nameKey, nameFallback);

        public string Description
        {
            get
            {
                string format = Services.Loc.TOrDefault(descKey, descFallback);
                if (descArgs.Length == 0) return format;
                try { return string.Format(System.Globalization.CultureInfo.CurrentCulture, format, descArgs); }
                catch (FormatException) { return format; }
            }
        }

        /// <summary>Öğenin görünen metinlerini anahtar + Türkçe yedek olarak tanımlar.
        /// Anahtarlar: item.&lt;tür&gt;.&lt;alt tür&gt; ve item.&lt;tür&gt;.&lt;alt tür&gt;.desc</summary>
        protected void SetText(string key, string name, string description, params object[] args)
        {
            nameKey = key;
            nameFallback = name ?? "";
            descKey = key + ".desc";
            descFallback = description ?? "";
            descArgs = args ?? Array.Empty<object>();
        }
        public string Icon { get; protected set; }
        public int Quantity { get; set; } = 1;

        /// <summary>Borsa tipi yakıt fiyat dalgalanması gibi dış sistemlerin fiyatı ayarlayabilmesi
        /// için setter'ı public bırakıldı - normal eşyalar için değişmez, sadece Fuel için kullanılır.</summary>
        public int Cost { get; set; }

        protected Item(string itemType, string name, string description, string icon)
        {
            ItemType = itemType;
            nameFallback = name ?? "";
            descFallback = description ?? "";
            Icon = icon;
        }

        public abstract bool Use(Vehicle vehicle);

        public virtual ItemData Serialize()
        {
            return new ItemData { ItemType = ItemType, SubType = "", Quantity = Quantity };
        }

        public virtual void Deserialize(ItemData data)
        {
            Quantity = data.Quantity;
        }
    }

    /// <summary>
    /// Yakıt sistemi
    /// </summary>
    public class Fuel : Item
    {
        public string FuelType { get; }
        public double FuelAmount { get; }

        public Fuel(string fuelType = "regular") : base("fuel", "", "", "")
        {
            var fuelTypes = new Dictionary<string, (string name, string icon, double amount, int cost)>
            {
                { "regular", ("⛽ Normal Yakıt", "⛽", 50, FuelRules.Price) },
                { "premium", ("🏁 Premium Yakıt", "🏁", 100, FuelRules.Price) },
                { "turbo", ("⚡ Turbo Yakıt", "⚡", 150, FuelRules.Price) }
            };

            if (fuelTypes.TryGetValue(fuelType, out var config))
            {
                FuelType = fuelType;
                SetText($"item.fuel.{fuelType}", config.name, "{0} yakıt birimi", config.amount);
                Icon = config.icon;
                FuelAmount = config.amount;
                Cost = config.cost;
            }
        }

        public override bool Use(Vehicle vehicle)
        {
            if (vehicle.Fuel >= vehicle.MaxFuel)
                return false;

            vehicle.Fuel = Math.Min(vehicle.MaxFuel, vehicle.Fuel + FuelAmount);
            return true;
        }

        public override ItemData Serialize()
        {
            var data = base.Serialize();
            data.SubType = FuelType;
            return data;
        }
    }

    /// <summary>
    /// Onarım sistemi
    /// </summary>
    public class RepairKit : Item
    {
        public string RepairType { get; }
        public int HealAmount { get; }

        public RepairKit(string repairType = "standard") : base("repair", "", "", "")
        {
            var repairTypes = new Dictionary<string, (string name, string icon, int heal, int cost)>
            {
                { "standard", ("🔧 Standart Onarım", "🔧", 30, 30) },
                { "advanced", ("⚙️ İleri Onarım", "⚙️", 70, 70) },
                { "full", ("🛠️ Tam Onarım", "🛠️", 100, 150) }
            };

            if (repairTypes.TryGetValue(repairType, out var config))
            {
                RepairType = repairType;
                SetText($"item.repair.{repairType}", config.name, "{0} HP tamir", config.heal);
                Icon = config.icon;
                HealAmount = config.heal;
                Cost = config.cost;
            }
        }

        public override bool Use(Vehicle vehicle)
        {
            // Onarım artık HP'nin yanı sıra lastik aşınmasını da sıfırlar ("bakıma girdi" hissi) -
            // HP zaten doluyken bile aşınmış lastikler varsa kullanım anlamlı sayılır.
            bool didSomething = false;

            if (vehicle.HP < vehicle.MaxHP)
            {
                vehicle.HP = Math.Min(vehicle.MaxHP, vehicle.HP + HealAmount);
                didSomething = true;
            }

            if (vehicle.TireWear > 0)
            {
                vehicle.TireWear = 0;
                didSomething = true;
            }

            return didSomething;
        }

        public override ItemData Serialize()
        {
            var data = base.Serialize();
            data.SubType = RepairType;
            return data;
        }
    }

    /// <summary>
    /// Upgrade sistemi
    /// </summary>
    public class Upgrade : Item
    {
        public string UpgradeType { get; }
        public string Effect { get; }
        public double Bonus { get; }

        private static readonly Dictionary<string, (string name, string icon, string effect, double bonus, int cost)> UpgradeTypes = new()
        {
            { "speed", ("🚀 Hız Yükseltmesi", "🚀", "speed", 0.2, 100) },
            { "acceleration", ("⚡ Hızlanma Yükseltmesi", "⚡", "acceleration", 0.15, 80) },
            { "efficiency", ("💚 Verimlilik Yükseltmesi", "💚", "efficiency", 0.25, 60) },
            { "durability", ("💪 Dayanıklılık Yükseltmesi", "💪", "durability", 0.3, 90) }
        };

        public Upgrade(string upgradeType = "speed") : base("upgrade", "", "", "")
        {
            if (UpgradeTypes.TryGetValue(upgradeType ?? "", out var config))
            {
                UpgradeType = upgradeType;
                // Açıklama eskiden iç efekt kimliğini ("speed +20%") doğrudan gösteriyordu - Türkçe
                // arayüzde İngilizce bir teknik kelime. Artık her yükseltmenin kendi metni var.
                SetText($"item.upgrade.{upgradeType}", config.name, "+%{0}", (int)Math.Round(config.bonus * 100));
                Icon = config.icon;
                Effect = config.effect;
                Bonus = config.bonus;
                Cost = config.cost;
            }
        }

        public override bool Use(Vehicle vehicle)
        {
            if (vehicle.Upgrades.Contains(UpgradeType))
                return false;

            vehicle.Upgrades.Add(UpgradeType);
            ApplyEffect(vehicle, Effect, Bonus);
            return true;
        }

        private static void ApplyEffect(Vehicle vehicle, string effect, double bonus)
        {
            switch (effect)
            {
                case "speed":
                    vehicle.MaxSpeed *= (1 + bonus);
                    break;
                case "acceleration":
                    vehicle.Acceleration *= (1 + bonus);
                    break;
                case "efficiency":
                    vehicle.FuelConsumption *= (1 - bonus);
                    break;
                case "durability":
                    vehicle.MaxHP = (int)(vehicle.MaxHP * (1 + bonus));
                    break;
            }
        }

        /// <summary>Kayıttan yüklenen aracın yükseltme etkilerini (yalnızca adları kaydedilir) yeniden uygular.</summary>
        public static void ApplyEffects(Vehicle vehicle, IEnumerable<string> upgradeTypes)
        {
            foreach (var type in upgradeTypes)
            {
                if (type != null && UpgradeTypes.TryGetValue(type, out var config))
                    ApplyEffect(vehicle, config.effect, config.bonus);
            }
        }

        public override ItemData Serialize()
        {
            var data = base.Serialize();
            data.SubType = UpgradeType;
            return data;
        }
    }

    /// <summary>
    /// Dekorasyon sistemi
    /// </summary>
    public class Decoration : Item
    {
        public string DecorationType { get; }

        public Decoration(string decorationType = "paint") : base("decoration", "", "", "")
        {
            var decorationTypes = new Dictionary<string, (string name, string icon, int cost)>
            {
                { "paint", ("🎨 Boya", "🎨", 20) },
                { "sticker", ("✨ Çıkartma", "✨", 15) },
                { "spoiler", ("🏎️ Spoiler", "🏎️", 50) },
                { "lights", ("💡 LED Işık", "💡", 40) }
            };

            if (decorationTypes.TryGetValue(decorationType, out var config))
            {
                DecorationType = decorationType;
                SetText($"item.decoration.{decorationType}", config.name, "Görünüş iyileştirmesi");
                Icon = config.icon;
                Cost = config.cost;
            }
        }

        public override bool Use(Vehicle vehicle)
        {
            // Boya artık gerçekten aracın rengini değiştiriyor (eskiden yalnızca listeye "paint"
            // yazılıyor, ekranda hiçbir şey olmuyordu) ve tekrar kullanılabiliyor: her seferinde
            // farklı bir renk.
            if (DecorationType == "paint")
            {
                vehicle.Paint(Vehicle.PickPaintHue(vehicle.PaintHue));
                return true;
            }

            if (vehicle.Decorations.Contains(DecorationType))
                return false;

            vehicle.Decorations.Add(DecorationType);
            return true;
        }

        public override ItemData Serialize()
        {
            var data = base.Serialize();
            data.SubType = DecorationType;
            return data;
        }
    }

    /// <summary>
    /// Item Factory - Item oluşturma
    /// </summary>
    public static class ItemFactory
    {
        public static Item CreateItem(string itemType, string subType = "standard")
        {
            return itemType switch
            {
                "fuel" => new Fuel(subType),
                "repair" => new RepairKit(subType),
                "upgrade" => new Upgrade(subType),
                "decoration" => new Decoration(subType),
                _ => null
            };
        }
    }

    public class ItemData
    {
        public string ItemType { get; set; }
        public string SubType { get; set; }
        public int Quantity { get; set; }
    }
}
