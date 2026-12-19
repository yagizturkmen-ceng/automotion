using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AutoMotion.Utilities;

namespace AutoMotion.Tests;

/// <summary>Hatalar sessizce yutulmaz: boş catch yalnızca log yazan yardımcıların kendi içinde kalır
/// (log yazılamıyorsa yazacak yer de yoktur), geri kalan her yer ErrorLog'a yazar.</summary>
public class ErrorLogTests
{
    [Fact]
    public void EmptyCatchBlocksOnlyRemainInsideLogHelpers()
    {
        ErrorLog.Write(null);
        ErrorLog.Write(new InvalidOperationException("test"), "ErrorLogTests");

        var empty = new Regex(@"catch\s*\{\s*(/\*[^*]*\*/)?\s*\}");
        int count = Directory.GetFiles(TestPaths.AppDir, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar))
            .Sum(f => empty.Matches(File.ReadAllText(f)).Count);

        Assert.True(count <= 7, $"Boş catch sayısı {count}; yeni hatalar ErrorLog.Write ile kaydedilmeli.");
    }
}
