using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace PerformansKontrol
{
    public sealed class BoostModeInfo
    {
        public int Index { get; set; }
        public string Name { get; set; }
        public string ShortTag { get; set; }
        public string BadgeText { get; set; }
        public string TechnicalDescription { get; set; }
        public string ThermalNote { get; set; }
        public string ExampleScenarios { get; set; }
        public Color AccentColor { get; set; }
    }

    public sealed class PresetProfile
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string ShortHint { get; set; }
        public string TooltipDetail { get; set; }
        public int BoostIndex { get; set; }
        public int MaxProcessorPct { get; set; }
        public Color AccentColor { get; set; }
    }

    public sealed class PowerSnapshot
    {
        public string SchemeGuid { get; set; }
        public string SchemeName { get; set; }
        public int AcBoostIndex { get; set; }
        public int DcBoostIndex { get; set; }
        public int AcMaxProcPct { get; set; }
        public int DcMaxProcPct { get; set; }
        public int AttributesValue { get; set; }
        public bool IsAdmin { get; set; }
        public bool IsOnAcPower { get; set; }
        public int BatteryPercent { get; set; }
        public string ErrorMessage { get; set; }

        public int EffectiveBoostIndex
        {
            get { return IsOnAcPower ? AcBoostIndex : DcBoostIndex; }
        }
    }

    public static class BoostCatalog
    {
        private static readonly List<BoostModeInfo> _modes = BuildModes();
        private static readonly List<PresetProfile> _presets = BuildPresets();

        public static IList<BoostModeInfo> Modes
        {
            get { return _modes.AsReadOnly(); }
        }

        public static IList<PresetProfile> Presets
        {
            get { return _presets.AsReadOnly(); }
        }

        public static BoostModeInfo GetByIndex(int index)
        {
            for (int i = 0; i < _modes.Count; i++)
            {
                if (_modes[i].Index == index)
                {
                    return _modes[i];
                }
            }
            return _modes[0];
        }

        private static List<BoostModeInfo> BuildModes()
        {
            return new List<BoostModeInfo>
            {
                new BoostModeInfo
                {
                    Index = 0,
                    Name = "Devre Dışı",
                    ShortTag = "En Serin",
                    BadgeText = "0",
                    TechnicalDescription = "Temel saat hızının (~3.3–3.8 GHz) üzerine asla çıkmaz; Turbo Boost tamamen kapalıdır.",
                    ThermalNote = "En düşük ısı (~53–65°C) ve düşük fan sesi",
                    ExampleScenarios = "Oyunlar (FPS ve yüksek CPU kullanan oyunlar), sessiz kullanım, film/dizi ve termal/Hall sensörü koruması.",
                    AccentColor = Color.FromRgb(45, 212, 191)
                },
                new BoostModeInfo
                {
                    Index = 3,
                    Name = "Verimli Etkin",
                    ShortTag = "Günlük",
                    BadgeText = "V",
                    TechnicalDescription = "Donanım güç verimliliği açısından uygun gördüğünde temel hızın üzerinde Boost açar.",
                    ThermalNote = "Boşta sakin; ağır yükte ~75–77°C görebilir",
                    ExampleScenarios = "Günlük masaüstü, çok sekmeli tarayıcı, hızlı uygulama açılışı ve ofis işleri.",
                    AccentColor = Color.FromRgb(245, 178, 66)
                },
                new BoostModeInfo
                {
                    Index = 2,
                    Name = "Agresif",
                    ShortTag = "Tam Güç",
                    BadgeText = "A",
                    TechnicalDescription = "İmkan bulduğu her an çıkabildiği en yüksek Boost frekansına (~4.5–5.1 GHz) hedeflenir.",
                    ThermalNote = "En yüksek anlık hız, hızlı sıcaklık sıçraması",
                    ExampleScenarios = "CPU render, video export, kod derleme ve büyük dosya sıkıştırma.",
                    AccentColor = Color.FromRgb(235, 97, 97)
                },
                new BoostModeInfo
                {
                    Index = 1,
                    Name = "Etkin",
                    ShortTag = "Kademeli",
                    BadgeText = "1",
                    TechnicalDescription = "Çalışma koşulları elverdiğinde temel hızın üzerine kademeli olarak Boost frekansı seçer.",
                    ThermalNote = "Yüksek sıcaklık (75°C+ kolayca görülür)",
                    ExampleScenarios = "Agresif kadar ani sıçramayan ancak Boost isteyen genel performans işleri.",
                    AccentColor = Color.FromRgb(96, 165, 250)
                },
                new BoostModeInfo
                {
                    Index = 4,
                    Name = "Verimli Israrlı",
                    ShortTag = "Sık Boost",
                    BadgeText = "I",
                    TechnicalDescription = "Donanım verimli bulduğu sürece temel hızın üzerindeki en yüksek Boost frekansını seçer.",
                    ThermalNote = "Verimli Etkin'den daha sık yüksek GHz ve ısı",
                    ExampleScenarios = "Boşta fazla yakmadan yükte yüksek tepki hızı istenen yoğun masaüstü işleri.",
                    AccentColor = Color.FromRgb(251, 146, 60)
                },
                new BoostModeInfo
                {
                    Index = 5,
                    Name = "Garanti Edilene Karşı Agresif",
                    ShortTag = "Sunucu",
                    BadgeText = "G",
                    TechnicalDescription = "İşlemcinin garanti edilen temel frekansının üzerindeki en yüksek hedef frekansı seçer.",
                    ThermalNote = "Çok sıcak; laptop için önerilmez",
                    ExampleScenarios = "Kesintisiz tavan frekans isteyen iş istasyonu / sunucu güç profilleri.",
                    AccentColor = Color.FromRgb(244, 114, 182)
                },
                new BoostModeInfo
                {
                    Index = 6,
                    Name = "Garanti Edilene Karşı Verimli Agresif",
                    ShortTag = "Özel",
                    BadgeText = "E",
                    TechnicalDescription = "Donanım verimli buldukça garanti edilen frekansın üzerindeki en yüksek hedef frekansı seçer.",
                    ThermalNote = "Sıcak; pratikte Verimli Israrlı'ya yakın",
                    ExampleScenarios = "Kurumsal veya sunucu güç profilleri için özel verimlilik hedefi.",
                    AccentColor = Color.FromRgb(167, 139, 250)
                }
            };
        }

        private static List<PresetProfile> BuildPresets()
        {
            return new List<PresetProfile>
            {
                new PresetProfile
                {
                    Id = "game_cool",
                    Title = "Oyun / Serin",
                    ShortHint = "Devre Dışı seçer",
                    TooltipDetail = "Boost'u tamamen kapatır (Devre Dışı) ve Maks. İşlemciyi %100 tutar. Oyunlarda serinlik ve termal/Hall sensörü koruması için ideal.",
                    BoostIndex = 0,
                    MaxProcessorPct = 100,
                    AccentColor = Color.FromRgb(45, 212, 191)
                },
                new PresetProfile
                {
                    Id = "daily_fast",
                    Title = "Günlük",
                    ShortHint = "Verimli Etkin seçer",
                    TooltipDetail = "Verimli Etkin modunu açar. Tarayıcı ve masaüstü işlerinde boşta sessiz kalıp gerektiğinde hızlı tepki verir.",
                    BoostIndex = 3,
                    MaxProcessorPct = 100,
                    AccentColor = Color.FromRgb(245, 178, 66)
                },
                new PresetProfile
                {
                    Id = "full_power",
                    Title = "Render / Güç",
                    ShortHint = "Agresif seçer",
                    TooltipDetail = "Agresif Boost modunu açar. Render, export veya kod derleme gibi maksimum CPU gücü gereken işler için.",
                    BoostIndex = 2,
                    MaxProcessorPct = 100,
                    AccentColor = Color.FromRgb(235, 97, 97)
                }
            };
        }
    }
}
