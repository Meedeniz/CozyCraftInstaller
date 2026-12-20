using System.Text;
using System.Text.Json;
using CozyCraft.Core;

internal static class FootstepTests
{
    public static void Run()
    {
        var stage = Directory.CreateTempSubdirectory("CozyCraft-Footsteps-");
        try
        {
            var json5 = Path.Combine(stage.FullName, "config/presencefootsteps/userconfig.json5");
            var legacy = Path.ChangeExtension(json5, ".json");
            void Apply() => Footsteps.Apply(stage.FullName);
            void Check(bool success)
            {
                if (!success) throw new Exception("Unexpected Presence Footsteps settings.");
            }
            Apply();
            using (var doc = JsonDocument.Parse(File.ReadAllBytes(json5)))
            {
                var volume = doc.RootElement.GetProperty("volume");
                Check(volume.GetProperty("clientPlayerVolume").GetInt32() == 25 &&
                    volume.EnumerateObject().Count() == 1 && !File.Exists(legacy));
            }

            const string original = """
                {
                  "sound": {"global":true,"footwear":false},
                  "volume": { /* Player's own volume */
                    "volume":70, "otherPlayerVolume":90, "clientPlayerVolume":100,
                    "hostileEntitiesVolume":100, "runningVolumeIncrease":12,
                  },
                  "other":{"clientPlayerVolume":61}
                }
                """;
            File.WriteAllText(json5, original, Encoding.UTF8);
            File.WriteAllText(legacy, "{}");
            Apply();
            Apply();
            Check(File.ReadAllText(json5) == original.Replace("\"clientPlayerVolume\":100", "\"clientPlayerVolume\":25")
                && File.ReadAllText(legacy) == "{}");

            File.Delete(json5);
            foreach (var existing in new[] { """{"sound":{"global":false}}""", """{"volume":{},"sound":{}}""",
                """{"volume":{"volume":57}}""", """{"volume":{"clientPlayerVolume":88}}""" })
            {
                File.WriteAllText(legacy, existing);
                Apply();
                using var doc = JsonDocument.Parse(File.ReadAllBytes(legacy));
                Check(doc.RootElement.GetProperty("volume").GetProperty("clientPlayerVolume").GetInt32() == 25
                    && !File.Exists(json5));
            }
            const string quieter = """{"volume":{"clientPlayerVolume":10}}""";
            File.WriteAllText(legacy, quieter);
            Apply();
            Check(File.ReadAllText(legacy) == quieter);

            foreach (var invalid in new[] { "{", """{"volume":[] }""", """{"volume":{"clientPlayerVolume":null}}""",
                """{"volume":{"clientPlayerVolume":85,"clientPlayerVolume":95}}""" })
            {
                File.WriteAllText(legacy, invalid);
                try { Apply(); throw new Exception("Invalid footstep settings accepted."); }
                catch (InvalidDataException) { Check(File.ReadAllText(legacy) == invalid); }
            }
            Console.WriteLine("PASS own footsteps at 25%, quieter choices, other sliders, Kirin format priority and reinstall");
        }
        finally { stage.Delete(true); }
    }
}
