using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using OpTicX.Engine.Update;

namespace OpTicX.Build
{
    static class Release
    {
        public static readonly string DefaultKeyDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".opticx");
        public const string PrivateName = "update-private.xml", SparePrivateName = "update-private-spare.xml";

        // Never overwrites: a lost private key would orphan every installed copy.
        public static int MakeKey(string root, string keyDir)
        {
            var primary = Path.Combine(keyDir, PrivateName);
            var spare = Path.Combine(keyDir, SparePrivateName);
            if (File.Exists(primary) || File.Exists(spare)) { Console.Error.WriteLine("Ya existe una clave en " + keyDir + "; no se sobrescribe."); return 2; }
            Directory.CreateDirectory(keyDir);
            var a = UpdateSignature.NewKey();
            var b = UpdateSignature.NewKey();
            File.WriteAllText(primary, a.PrivateXml);
            File.WriteAllText(spare, b.PrivateXml);
            File.WriteAllText(Path.Combine(root, "src", "OpTicX.Engine", "Update", "UpdatePublicKey.xml"), UpdateSignature.KeysXml(new[] { a.PublicXml, b.PublicXml }));
            Console.WriteLine("Claves privadas: " + primary + " y " + spare);
            Console.WriteLine("Copia las dos a un USB. La de reserva solo se usa si la principal se pierde o se filtra.");
            Console.WriteLine("Clave pública escrita en src/OpTicX.Engine/Update/UpdatePublicKey.xml; recompila antes de publicar.");
            return 0;
        }

        // appLayoutDir is the same Executables folder the playbook ships.
        public static int Make(string appLayoutDir, string outDir, string version, string privateKeyPath, string notesEs, string notesEn)
        {
            if (!File.Exists(privateKeyPath)) { Console.Error.WriteLine("No se encontró la clave privada: " + privateKeyPath); return 2; }
            var zipName = UpdateChecker.ZipNameFor(new Version(version));
            var zip = Path.Combine(outDir, zipName);
            if (File.Exists(zip)) File.Delete(zip);
            ZipFile.CreateFromDirectory(appLayoutDir, zip, CompressionLevel.Optimal, false);

            var manifest = new UpdateManifest
            {
                Version = version,
                Zip = zipName,
                Sha256 = SafeZip.Sha256(zip),
                Notes = new Dictionary<string, string> { ["es"] = notesEs ?? "", ["en"] = notesEn ?? "" },
                ReapplySince = OpTicX.Engine.Install.ProfileReapply.RequiredSince.ToString(3),
            }.ToJson();
            var sig = UpdateSignature.Sign(manifest, File.ReadAllText(privateKeyPath));
            File.WriteAllBytes(Path.Combine(outDir, UpdateChecker.ManifestName), manifest);
            File.WriteAllText(Path.Combine(outDir, UpdateChecker.SigName), sig, Encoding.ASCII);

            // The built Engine embeds the trusted keys as plain text: its bytes must contain this key's modulus.
            // (Loading the dll here would return the build tool's own copy of OpTicX.Engine.)
            string modulus;
            using (var rsa = new System.Security.Cryptography.RSACryptoServiceProvider()) { rsa.PersistKeyInCsp = false; rsa.FromXmlString(File.ReadAllText(privateKeyPath)); modulus = Convert.ToBase64String(rsa.ExportParameters(false).Modulus); }
            var engineText = Encoding.ASCII.GetString(File.ReadAllBytes(Path.Combine(appLayoutDir, "OpTicX.Engine.dll")));
            if (!engineText.Contains(modulus))
            {
                Console.Error.WriteLine("La app compilada no confía en esta clave. Ejecuta --make-update-key y recompila en Release.");
                return 4;
            }
            Console.WriteLine("Creado: " + zip);
            Console.WriteLine("Creado: " + Path.Combine(outDir, UpdateChecker.ManifestName) + " y " + UpdateChecker.SigName);
            return 0;
        }
    }
}
