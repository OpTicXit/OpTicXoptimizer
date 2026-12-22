using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using OpTicX.Engine.Update;

namespace OpTicX.Build
{
    // Two steps, so the files that are tested are the files that get signed: Prepare (no keys) and Sign.
    // Every release carries two signatures: the current key's, the only one the app trusts since 0.9.10, and the first
    // key's under the old name, for 0.9.9 and older. Those jump straight to the latest version, whichever they skipped.
    public static class Release
    {
        public static readonly string DefaultKeyDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".opticx");
        public const string PrivateName = "update-private-2.xml", SparePrivateName = "update-private-2-spare.xml", LegacyPrivateName = "update-private.xml";

        // The public keys 0.9.9 and older trust.
        public static IReadOnlyList<string> InstalledKeys()
        {
            using (var s = typeof(Release).Assembly.GetManifestResourceStream("OpTicX.Build.InstalledPublicKeys.xml"))
            using (var r = new StreamReader(s)) return UpdateSignature.ParseKeys(r.ReadToEnd());
        }

        // Never overwrites: a lost private key would orphan every installed copy. The first pair is neither read nor touched.
        public static int MakeKey(string root, string keyDir)
        {
            var primary = Path.Combine(keyDir, PrivateName);
            var spare = Path.Combine(keyDir, SparePrivateName);
            if (File.Exists(primary) || File.Exists(spare)) { Console.Error.WriteLine("Ya existen las llaves nuevas en " + keyDir + "; no se sobrescriben."); return 2; }
            Directory.CreateDirectory(keyDir);
            var a = UpdateSignature.NewKey();
            var b = UpdateSignature.NewKey();
            File.WriteAllText(primary, a.PrivateXml);
            File.WriteAllText(spare, b.PrivateXml);
            File.WriteAllText(Path.Combine(root, "src", "OpTicX.Engine", "Update", "UpdatePublicKey.xml"), UpdateSignature.KeysXml(new[] { a.PublicXml, b.PublicXml }));
            Console.WriteLine("Llaves privadas nuevas: " + primary + " y " + spare);
            Console.WriteLine("Copia las dos a un USB y no las pegues en ningún chat. Conserva también las antiguas: firman para la 0.9.9 y anteriores.");
            Console.WriteLine("Clave pública escrita en src/OpTicX.Engine/Update/UpdatePublicKey.xml; recompila antes de publicar.");
            return 0;
        }

        // appLayoutDir is the same Executables folder the playbook ships.
        public static int Prepare(string appLayoutDir, string outDir, string version, string notesEs, string notesEn)
        {
            var zipName = UpdateChecker.ZipNameFor(new Version(version));
            var zip = Path.Combine(outDir, zipName);
            if (File.Exists(zip)) File.Delete(zip);
            ZipFile.CreateFromDirectory(appLayoutDir, zip, CompressionLevel.Optimal, false);
            File.WriteAllBytes(Path.Combine(outDir, UpdateChecker.ManifestName), new UpdateManifest
            {
                Version = version,
                Zip = zipName,
                Sha256 = SafeZip.Sha256(zip),
                Notes = new Dictionary<string, string> { ["es"] = notesEs ?? "", ["en"] = notesEn ?? "" },
                ReapplySince = OpTicX.Engine.Install.ProfileReapply.RequiredSince.ToString(3),
            }.ToJson());
            Console.WriteLine("Creado: " + zip + " y " + UpdateChecker.ManifestName + ", sin firmar. Falta: --sign");
            return 0;
        }

        // Writes nothing unless both signatures and the zip are right.
        public static int Sign(string dir, string privateKeyPath, string legacyKeyPath, IReadOnlyList<string> installedKeys)
        {
            int Fail(int code, string why) { Console.Error.WriteLine(why); return code; }
            var manifestPath = Path.Combine(dir, UpdateChecker.ManifestName);
            if (!File.Exists(manifestPath)) return Fail(2, "No hay nada preparado en " + dir + ". Ejecuta antes --release.");
            foreach (var k in new[] { privateKeyPath, legacyKeyPath })
                if (!File.Exists(k)) return Fail(2, "No se encontró la llave privada: " + k);

            var manifest = File.ReadAllBytes(manifestPath);
            var m = UpdateManifest.Parse(manifest);
            var zip = Path.Combine(dir, m.Zip);
            if (!File.Exists(zip) || SafeZip.Sha256(zip) != m.Sha256) return Fail(5, "El ZIP no es el que se preparó. Repite --release.");

            // The built Engine embeds the trusted keys as plain text. (Loading the dll here would return the build tool's own copy.)
            string engine;
            using (var z = ZipFile.OpenRead(zip))
            using (var s = z.GetEntry("OpTicX.Engine.dll").Open())
            using (var ms = new MemoryStream()) { s.CopyTo(ms); engine = Encoding.ASCII.GetString(ms.ToArray()); }
            string Modulus(string keyXml) => System.Xml.Linq.XElement.Parse(keyXml).Element("Modulus").Value.Trim();
            if (installedKeys.Any(k => engine.Contains(Modulus(k)))) return Fail(4, "La app compilada todavía confía en las llaves antiguas. Ejecuta --make-update-key, recompila y repite --release.");
            var key = File.ReadAllText(privateKeyPath);
            if (!engine.Contains(Modulus(key))) return Fail(4, "La app compilada no confía en esta llave. Recompila y repite --release.");

            var legacy = UpdateSignature.Sign(manifest, File.ReadAllText(legacyKeyPath));
            if (!UpdateSignature.Verify(manifest, legacy, installedKeys)) return Fail(4, "La llave antigua no es la de la 0.9.9: quien la tenga no podría actualizar.");
            File.WriteAllText(Path.Combine(dir, UpdateChecker.SigName), UpdateSignature.Sign(manifest, key), Encoding.ASCII);
            File.WriteAllText(Path.Combine(dir, UpdateChecker.LegacySigName), legacy, Encoding.ASCII);
            Console.WriteLine("Firmada la " + m.Version + ". Sube a GitHub: " + string.Join(", ", m.Zip, UpdateChecker.ManifestName, UpdateChecker.SigName, UpdateChecker.LegacySigName) + " y los dos .apbx.");
            return 0;
        }
    }
}
