using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace FormWind.Convert;

/// <summary>
/// <code>
/// formwind-convert &lt;dosya.Designer.cs | dosya.Designer.vb | klasör&gt; [--write] [--config tw.config.json] [--report rapor.md] [--tolerance 10]
/// formwind-convert &lt;klasör&gt; --audit [--report tarama.md]
/// </code>
/// Varsayılan kuru çalıştırmadır: ne değişeceğini yazar, dosyaya dokunmaz. <c>--write</c> dosyaları yerinde günceller
/// (önce değişiklikleri commit'leyin; geri dönüş git ile yapılır).
/// </summary>
public static class Program
{
    public static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (args.Length == 0 || args.Contains("--help") || args.Contains("-h"))
        {
            Console.WriteLine("Kullanım: formwind-convert <dosya.Designer.cs | dosya.Designer.vb | klasör> [--write] [--config tw.config.json] [--report rapor.md] [--tolerance 10]");
            Console.WriteLine("Sabit BackColor/ForeColor/Font/Padding/FlatAppearance atamalarını TailwindProvider class'larına çevirir.");
            Console.WriteLine("Varsayılan kuru çalıştırmadır; --write dosyaları günceller.");
            Console.WriteLine("--audit: geçiş öncesi tarama; Designer dışı kodda elle bakılacak yerleri (kodda atanan renkler, liste öğesi");
            Console.WriteLine("renkleri, kendi çizen kontroller, görselli sabit butonlar, SetWindowTheme, RTF) listeler, dosyalara dokunmaz.");
            Console.WriteLine("--tokens tokens.json [--config tw.config.json] [--write]: W3C tasarım token'larını (Figma Variables, Tokens Studio)");
            Console.WriteLine("tema dosyasının colors, borderRadius, fontSize, spacing ve boxShadow bölümlerine aktarır.");
            return args.Length == 0 ? 1 : 0;
        }

        if (Option(args, "--tokens") is string tokenFile) return ImportTokens(tokenFile, Option(args, "--config"), args.Contains("--write"));

        string target = args[0];
        if (args.Contains("--audit")) return Audit(target, Option(args, "--report"));
        bool write = args.Contains("--write");
        string? config = Option(args, "--config");
        string? report = Option(args, "--report");
        double tolerance = double.TryParse(Option(args, "--tolerance"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var t) ? t : 10;

        var files = Directory.Exists(target)
            ? Directory.GetFiles(target, "*.Designer.cs", SearchOption.AllDirectories)
                .Concat(Directory.GetFiles(target, "*.Designer.vb", SearchOption.AllDirectories))
                .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)).ToArray()
            : File.Exists(target) ? new[] { target } : Array.Empty<string>();
        if (files.Length == 0)
        {
            Console.Error.WriteLine($"Designer dosyası bulunamadı: {target}");
            return 2;
        }

        var theme = config != null ? TwTheme.Load(config) : new TwTheme();
        var converter = new DesignerConverter(theme) { ColorTolerance = tolerance };
        // Uygulamanın kendi kontrol tipleri (örn. ToolStripComboBox'tan türeyen bir sınıf) kaynak koddan çözülür: hedef klasör
        // ve kardeş projeler için üst klasörü taranır.
        var root = Directory.Exists(target) ? Path.GetFullPath(target) : Path.GetDirectoryName(Path.GetFullPath(target))!;
        var searchRoot = Directory.GetParent(root)?.FullName ?? root;
        var sources = Directory.EnumerateFiles(searchRoot, "*.cs", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(searchRoot, "*.vb", SearchOption.AllDirectories))
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                        && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar))
            .Select(f => { try { return File.ReadAllText(f); } catch (IOException) { return ""; } });
        converter.BaseTypes = DesignerConverter.CollectBaseTypes(sources);
        var markdown = new StringBuilder("# FormWind dönüştürme raporu\n\n");
        int changedFiles = 0, classCount = 0, noteCount = 0;

        foreach (var file in files)
        {
            // Dosyanın BOM'u korunur: BOM'suz dosyaya BOM eklemek her dosyada gereksiz bir diff satırı üretir.
            var bytes = File.ReadAllBytes(file);
            bool bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
            var source = File.ReadAllText(file);
            var result = converter.Convert(source);
            var relevant = result.Controls.Where(c => c.Classes.Count > 0 || c.Notes.Count > 0).ToList();
            if (relevant.Count == 0) continue;

            Console.WriteLine($"\n{file}");
            markdown.Append($"## {Path.GetFileName(file)}\n\n");
            if (result.ProviderAdded)
            {
                Console.WriteLine($"  + TailwindProvider eklendi ({result.ProviderName})");
                markdown.Append($"TailwindProvider eklendi: `{result.ProviderName}`.\n\n");
            }
            foreach (var note in result.FileNotes)
            {
                Console.WriteLine($"  ! {note}");
                markdown.Append($"⚠ {note}\n\n");
                noteCount++;
            }
            foreach (var control in relevant)
            {
                var classes = string.Join(" ", control.Classes.Distinct());
                Console.WriteLine($"  {control.Control}: {(classes.Length > 0 ? classes : "(çevrilen yok)")}");
                // Yalnızca not düşülen (çevrilmeyen) kontrolde boş bir class kodu yazılmaz.
                markdown.Append(classes.Length > 0 ? $"- **{control.Control}**: `{classes}`\n" : $"- **{control.Control}**: (çevrilen yok)\n");
                foreach (var note in control.Notes)
                {
                    Console.WriteLine($"    ! {note}");
                    markdown.Append($"  - ⚠ {note}\n");
                }
                classCount += control.Classes.Count;
                noteCount += control.Notes.Count;
            }
            markdown.Append('\n');

            if (result.Changed)
            {
                changedFiles++;
                if (write) File.WriteAllText(file, result.Source, new UTF8Encoding(bom));
            }
        }

        // İkinci çalıştırmada (dosyalar zaten çevrilmiş) hiçbir dosya değişmez; "güncellendi" yazılmaz.
        var outcome = changedFiles == 0 ? "Değiştirilecek bir şey yok."
            : write ? "Dosyalar güncellendi." : "Kuru çalıştırma: dosyalar değişmedi (--write ile uygulayın).";
        Console.WriteLine($"\n{changedFiles} dosya, {classCount} class, {noteCount} not. {outcome}");
        if (report != null) File.WriteAllText(report, markdown.ToString(), new UTF8Encoding(true));
        return 0;
    }

    // Geçiş öncesi tarama: yalnızca okur; özet konsola, ayrıntı --report dosyasına (yoksa konsola).
    private static int Audit(string target, string? report)
    {
        if (!Directory.Exists(target) && !File.Exists(target))
        {
            Console.Error.WriteLine($"Klasör ya da dosya bulunamadı: {target}");
            return 2;
        }
        var findings = MigrationAudit.AuditPath(target);
        var markdown = MigrationAudit.Report(findings, target);
        foreach (AuditCategory category in Enum.GetValues(typeof(AuditCategory)))
            Console.WriteLine($"{MigrationAudit.Title(category)}: {findings.Count(f => f.Category == category)}");
        if (report != null)
        {
            File.WriteAllText(report, markdown, new UTF8Encoding(true));
            Console.WriteLine();
            Console.WriteLine($"{findings.Count} yer. Rapor: {report}");
        }
        else
        {
            Console.WriteLine();
            Console.WriteLine(markdown);
        }
        return 0;
    }

    // Dry run prints the merged theme; --write saves it to the theme file (default tw.config.json). The result is loaded as a
    // theme before it is written, so a file FormWind would reject is never saved.
    private static int ImportTokens(string tokenFile, string? config, bool write)
    {
        if (!File.Exists(tokenFile))
        {
            Console.Error.WriteLine($"Token dosyası bulunamadı: {tokenFile}");
            return 2;
        }

        var configPath = config ?? "tw.config.json";
        var existing = File.Exists(configPath) ? File.ReadAllText(configPath) : null;
        string merged;
        TokenImporter.Result result;
        try
        {
            result = TokenImporter.Import(File.ReadAllText(tokenFile));
            merged = TokenImporter.Merge(existing, result);
            TwTheme.FromJson(merged);
        }
        catch (FormatException ex)
        {
            Console.Error.WriteLine($"Token'lar aktarılamadı: {ex.Message}");
            return 2;
        }

        foreach (var (key, section) in result.Sections())
            Console.WriteLine($"{key}: {section.Count}");
        foreach (var skipped in result.Skipped)
            Console.WriteLine($"  atlandı: {skipped}");

        if (!write)
        {
            Console.WriteLine();
            Console.WriteLine(merged);
            Console.WriteLine($"\nKuru çalıştırma: {configPath} değişmedi; yazmak için --write.");
            return 0;
        }

        if (existing != null && HasComments(existing))
            Console.WriteLine($"Uyarı: {configPath} içindeki yorumlar yeni dosyada yer almaz (geri dönüş git ile).");
        File.WriteAllText(configPath, merged + Environment.NewLine);
        Console.WriteLine($"{result.Count} token {configPath} dosyasına yazıldı.");
        return 0;
    }

    // The file parsed without comment support fails only when it has comments (it parsed with them above).
    private static bool HasComments(string json)
    {
        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(json, new System.Text.Json.JsonDocumentOptions { AllowTrailingCommas = true });
            return false;
        }
        catch (System.Text.Json.JsonException)
        {
            return true;
        }
    }

    private static string? Option(IReadOnlyList<string> args, string name)
    {
        for (int i = 0; i < args.Count - 1; i++)
            if (args[i] == name) return args[i + 1];
        return null;
    }
}
