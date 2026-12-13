using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace OpTicX.Engine.Update
{
    [DataContract]
    public class UpdateManifest
    {
        [DataMember(Name = "version", Order = 1)] public string Version { get; set; }
        [DataMember(Name = "zip", Order = 2)] public string Zip { get; set; }
        [DataMember(Name = "sha256", Order = 3)] public string Sha256 { get; set; }
        [DataMember(Name = "notes", Order = 4)] public Dictionary<string, string> Notes { get; set; } = new Dictionary<string, string>();

        // ProfileReapply.RequiredSince of the published build: a PC whose profile was applied by an older version restarts after installing.
        [DataMember(Name = "reapplySince", Order = 5, EmitDefaultValue = false)] public string ReapplySince { get; set; }

        static readonly DataContractJsonSerializer Serializer = new DataContractJsonSerializer(typeof(UpdateManifest),
            new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });

        public static UpdateManifest Parse(byte[] json)
        {
            try { using (var s = new MemoryStream(json)) return (UpdateManifest)Serializer.ReadObject(s); }
            catch (SerializationException e) { throw new InvalidDataException("update.json is not valid", e); }
        }

        public byte[] ToJson()
        {
            using (var s = new MemoryStream()) { Serializer.WriteObject(s, this); return s.ToArray(); }
        }
    }
}
