using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Win32;

// AutoMotion otomatik kurulum aracı.
// En son GitHub sürümünü bulur, paketi indirir, %LocalAppData%\Programs\AutoMotion
// klasörüne açar ve Masaüstü ile Başlat menüsü kısayollarını oluşturur.

const string Repo = "yagizturkmen-ceng/automotion";
const string PaketAdi = "AutoMotion-win-x64.zip";
const string UygulamaAdi = "AutoMotion";
const string KayitYolu = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\AutoMotion";

var kurulumKlasoru = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "Programs", UygulamaAdi);

// Kaldırma: kurulu klasördeki bu exe "--kaldir" ile çağrılır (Ayarlar > Uygulamalar)
if (args.Contains("--kaldir"))
{
    Kaldir();
    return;
}

try
{
    Console.Title = "AutoMotion Kurulum";
    Console.WriteLine("=== AutoMotion Kurulum ===");
    Console.WriteLine();

    using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(20) };
    http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("AutoMotionKurulum", "1.0"));
    http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));

    // 1) En son sürümü bul
    Console.WriteLine("En son sürüm aranıyor...");
    var indirmeAdresi = await SonSurumIndirmeAdresi(http);

    // 2) Paketi indir
    var geciciZip = Path.Combine(Path.GetTempPath(), $"AutoMotion-{Guid.NewGuid():N}.zip");
    await IndirAsync(http, indirmeAdresi, geciciZip);

    // 3) Çalışan uygulamayı kapat (dosyalar kilitli olabilir)
    foreach (var surec in Process.GetProcessesByName(UygulamaAdi))
    {
        Console.WriteLine("Çalışan AutoMotion kapatılıyor...");
        try { surec.Kill(entireProcessTree: true); surec.WaitForExit(5000); } catch { }
    }

    // 4) Eski kurulumu temizle (kullanıcı verileri %AppData%\AutoMotion'da, burada değil)
    if (Directory.Exists(kurulumKlasoru))
    {
        Console.WriteLine("Eski sürüm kaldırılıyor...");
        Directory.Delete(kurulumKlasoru, recursive: true);
    }

    // 5) Aç
    Console.WriteLine($"Dosyalar açılıyor: {kurulumKlasoru}");
    Directory.CreateDirectory(kurulumKlasoru);
    ZipFile.ExtractToDirectory(geciciZip, kurulumKlasoru, overwriteFiles: true);
    File.Delete(geciciZip);

    var calistirilabilir = Directory.GetFiles(kurulumKlasoru, $"{UygulamaAdi}.exe", SearchOption.AllDirectories)
        .OrderBy(p => p.Length)
        .FirstOrDefault()
        ?? throw new FileNotFoundException($"{UygulamaAdi}.exe paketin içinde bulunamadı.");

    // 6) Kısayollar
    var masaustu = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    var baslatMenusu = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs");

    KisayolOlustur(Path.Combine(masaustu, $"{UygulamaAdi}.lnk"), calistirilabilir);
    KisayolOlustur(Path.Combine(baslatMenusu, $"{UygulamaAdi}.lnk"), calistirilabilir);
    Console.WriteLine("Masaüstü ve Başlat menüsü kısayolları oluşturuldu.");

    // 7) Kaldırıcıyı kur ve Ayarlar > Uygulamalar listesine kaydet
    var kaldirici = Path.Combine(kurulumKlasoru, "AutoMotionKurulum.exe");
    File.Copy(Environment.ProcessPath!, kaldirici, overwrite: true);
    KayitYaz(kurulumKlasoru, calistirilabilir, kaldirici);

    Console.WriteLine();
    Console.WriteLine("Kurulum tamamlandı, patron.");
    Console.WriteLine("Şimdi AutoMotion başlatılıyor...");
    Process.Start(new ProcessStartInfo(calistirilabilir) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(calistirilabilir)! });
}
catch (Exception ex)
{
    Console.WriteLine();
    Console.WriteLine("HATA: kurulum tamamlanamadı.");
    Console.WriteLine(ex.Message);
    Console.WriteLine();
    Console.WriteLine("İnternet bağlantınızı kontrol edip tekrar deneyin.");
}

Console.WriteLine();
Console.WriteLine("Çıkmak için Enter tuşuna basın...");
Console.ReadLine();

// ---------------------------------------------------------------------------

static async Task<string> SonSurumIndirmeAdresi(HttpClient http)
{
    using var yanit = await http.GetAsync($"https://api.github.com/repos/{Repo}/releases/latest");
    yanit.EnsureSuccessStatusCode();

    using var belge = JsonDocument.Parse(await yanit.Content.ReadAsStringAsync());
    foreach (var varlik in belge.RootElement.GetProperty("assets").EnumerateArray())
    {
        if (varlik.GetProperty("name").GetString() == PaketAdi)
            return varlik.GetProperty("browser_download_url").GetString()!;
    }
    throw new InvalidOperationException($"Son sürümde {PaketAdi} dosyası yok.");
}

static async Task IndirAsync(HttpClient http, string adres, string hedef)
{
    using var yanit = await http.GetAsync(adres, HttpCompletionOption.ResponseHeadersRead);
    yanit.EnsureSuccessStatusCode();

    var toplam = yanit.Content.Headers.ContentLength ?? -1L;
    await using var kaynak = await yanit.Content.ReadAsStreamAsync();
    await using var cikis = File.Create(hedef);

    var tampon = new byte[81920];
    long okunan = 0;
    int sonYuzde = -1;
    int n;
    while ((n = await kaynak.ReadAsync(tampon)) > 0)
    {
        await cikis.WriteAsync(tampon.AsMemory(0, n));
        okunan += n;
        if (toplam > 0)
        {
            var yuzde = (int)(okunan * 100 / toplam);
            if (yuzde != sonYuzde && yuzde % 5 == 0)
            {
                Console.WriteLine($"İndiriliyor... %{yuzde}");
                sonYuzde = yuzde;
            }
        }
    }
    Console.WriteLine($"İndirme tamamlandı ({okunan / 1024 / 1024} MB).");
}

static void KayitYaz(string klasor, string exe, string kaldirici)
{
    using var anahtar = Registry.CurrentUser.CreateSubKey(KayitYolu);
    anahtar.SetValue("DisplayName", "AutoMotion");
    anahtar.SetValue("DisplayVersion", "1.0.0");
    anahtar.SetValue("Publisher", "Yağız");
    anahtar.SetValue("InstallLocation", klasor);
    anahtar.SetValue("DisplayIcon", exe);
    anahtar.SetValue("UninstallString", $"\"{kaldirici}\" --kaldir");
    anahtar.SetValue("NoModify", 1, RegistryValueKind.DWord);
    anahtar.SetValue("NoRepair", 1, RegistryValueKind.DWord);
}

static void Kaldir()
{
    Console.WriteLine("=== AutoMotion Kaldırma ===");

    foreach (var surec in Process.GetProcessesByName(UygulamaAdi))
    {
        try { surec.Kill(entireProcessTree: true); surec.WaitForExit(5000); } catch { }
    }

    var masaustu = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    var baslatMenusu = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs");
    TryDelete(Path.Combine(masaustu, $"{UygulamaAdi}.lnk"));
    TryDelete(Path.Combine(baslatMenusu, $"{UygulamaAdi}.lnk"));

    try { Registry.CurrentUser.DeleteSubKeyTree(KayitYolu, throwOnMissingSubKey: false); } catch { }

    // Bu exe kendini silemez; kapandıktan birkaç saniye sonra klasörü cmd siler.
    // Kullanıcı verileri (%AppData%\AutoMotion) korunur.
    Console.WriteLine("AutoMotion kaldırıldı, patron.");
    Console.WriteLine("Kayıtlı verileriniz (%AppData%\\AutoMotion) korunur; isterseniz elle silebilirsiniz.");
    Console.WriteLine();
    Console.WriteLine("Kapatmak için Enter tuşuna basın...");
    Console.ReadLine();

    // Exe kapandıktan sonra klasörü sil
    var klasor = Path.GetDirectoryName(Environment.ProcessPath!)!;
    Process.Start(new ProcessStartInfo("cmd.exe",
        $"/c ping 127.0.0.1 -n 4 >nul & rmdir /s /q \"{klasor}\"")
    { UseShellExecute = false, CreateNoWindow = true });
}

static void TryDelete(string yol)
{
    try { if (File.Exists(yol)) File.Delete(yol); } catch { }
}

static void KisayolOlustur(string kisayolYolu, string hedefExe)
{
    Directory.CreateDirectory(Path.GetDirectoryName(kisayolYolu)!);
    // WScript.Shell COM nesnesi, PowerShell üzerinden; yollar argüman olarak geçer
    var betik = "$s=(New-Object -ComObject WScript.Shell).CreateShortcut($args[0]);" +
                "$s.TargetPath=$args[1];$s.WorkingDirectory=(Split-Path $args[1]);$s.Save()";

    var psi = new ProcessStartInfo("powershell.exe")
    {
        UseShellExecute = false,
        CreateNoWindow = true,
    };
    psi.ArgumentList.Add("-NoProfile");
    psi.ArgumentList.Add("-ExecutionPolicy");
    psi.ArgumentList.Add("Bypass");
    psi.ArgumentList.Add("-Command");
    psi.ArgumentList.Add(betik);
    psi.ArgumentList.Add(kisayolYolu);
    psi.ArgumentList.Add(hedefExe);

    using var surec = Process.Start(psi)!;
    surec.WaitForExit();
    if (surec.ExitCode != 0)
        throw new InvalidOperationException($"Kısayol oluşturulamadı: {kisayolYolu}");
}
