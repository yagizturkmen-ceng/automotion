using System;
using System.Collections.Generic;

namespace AutoMotion.Models
{
    public enum CliAction { AddCar, Horn, Stop, Resume }

    /// <summary>Komut satırından gelen tek bir komut. AddCar için Type/Brand dolu olabilir.</summary>
    public readonly record struct CliCommand(CliAction Action, string Type = "", string Brand = "");

    /// <summary>
    /// Komut satırı argümanlarını komutlara çevirir (saf mantık, testli). Örnek:
    /// AutoMotion.exe --add-car truck:hauler --horn --stop
    /// Bilinmeyen argümanlar yok sayılır; böylece başlatıcıların eklediği ek argümanlar zarar vermez.
    /// </summary>
    public static class CliCommands
    {
        public static IReadOnlyList<CliCommand> Parse(IReadOnlyList<string> args)
        {
            var result = new List<CliCommand>();
            if (args == null) return result;

            for (int i = 0; i < args.Count; i++)
            {
                string arg = (args[i] ?? "").Trim().ToLowerInvariant();
                switch (arg)
                {
                    case "--add-car":
                        string type = "car", brand = "";
                        if (i + 1 < args.Count && !string.IsNullOrWhiteSpace(args[i + 1]) && !args[i + 1].StartsWith("-"))
                        {
                            string value = args[++i].Trim().ToLowerInvariant();
                            int sep = value.IndexOfAny(new[] { ':', '|' });
                            type = sep >= 0 ? value.Substring(0, sep) : value;
                            brand = sep >= 0 ? value.Substring(sep + 1) : "";
                        }
                        result.Add(new CliCommand(CliAction.AddCar, type, brand));
                        break;
                    case "--horn": result.Add(new CliCommand(CliAction.Horn)); break;
                    case "--stop": result.Add(new CliCommand(CliAction.Stop)); break;
                    case "--resume": result.Add(new CliCommand(CliAction.Resume)); break;
                }
            }
            return result;
        }
    }
}
