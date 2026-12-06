using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Xml.Linq;

namespace OpTicX.Engine.Update
{
    // RSA-SHA256 (PKCS#1 v1.5) over the exact manifest bytes; keys in RSA XML format.
    public static class UpdateSignature
    {
        public const int KeyBits = 3072;

        public static (string PrivateXml, string PublicXml) NewKey()
        {
            using (var rsa = new RSACryptoServiceProvider(KeyBits)) { rsa.PersistKeyInCsp = false; return (rsa.ToXmlString(true), rsa.ToXmlString(false)); }
        }

        public static string Sign(byte[] data, string privateXml)
        {
            using (var rsa = new RSACryptoServiceProvider()) { rsa.PersistKeyInCsp = false; rsa.FromXmlString(privateXml); return Convert.ToBase64String(rsa.SignData(data, CryptoConfig.MapNameToOID("SHA256"))); }
        }

        public static bool Verify(byte[] data, string sigBase64, IEnumerable<string> publicXmls)
        {
            byte[] sig;
            try { sig = Convert.FromBase64String((sigBase64 ?? "").Trim()); } catch (FormatException) { return false; }
            foreach (var key in publicXmls ?? Enumerable.Empty<string>())
            {
                try
                {
                    using (var rsa = new RSACryptoServiceProvider())
                    {
                        rsa.PersistKeyInCsp = false;
                        rsa.FromXmlString(key);
                        if (rsa.VerifyData(data, CryptoConfig.MapNameToOID("SHA256"), sig)) return true;
                    }
                }
                catch (CryptographicException) { }
            }
            return false;
        }

        public static IReadOnlyList<string> ParseKeys(string keysXml) =>
            XDocument.Parse(keysXml).Root.Elements("RSAKeyValue").Select(e => e.ToString(SaveOptions.DisableFormatting)).ToList();

        public static string KeysXml(IEnumerable<string> publicXmls) =>
            new XElement("keys", publicXmls.Select(XElement.Parse)).ToString();

        public static IReadOnlyList<string> EmbeddedPublicKeys()
        {
            using (var s = typeof(UpdateSignature).Assembly.GetManifestResourceStream("OpTicX.Engine.Update.UpdatePublicKey.xml"))
            {
                if (s == null) return new string[0];
                using (var r = new StreamReader(s)) return ParseKeys(r.ReadToEnd());
            }
        }
    }
}
