using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.Serialization;

namespace Bongtu
{
    public sealed class Preferences
    {
        public string LastPrinter = "";
        public string LastEnvelope = "";
        public List<Adjustment> Adjustments = new List<Adjustment>();

        public Adjustment For(string printer, string envelope)
        {
            var result = Adjustments.Find(a => a.Printer == printer && a.EnvelopeName == envelope);
            return result ?? new Adjustment { Printer = printer, EnvelopeName = envelope };
        }

        public void Put(Adjustment value)
        {
            Adjustments.RemoveAll(a => a.Printer == value.Printer && a.EnvelopeName == value.EnvelopeName);
            Adjustments.Add(value);
        }

        internal static string Location
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "BongtuPrint", "settings.xml"); }
        }

        public static Preferences Load(string path)
        {
            if (File.Exists(path))
            {
                try
                {
                    using (var file = File.OpenRead(path))
                        return (Preferences)new XmlSerializer(typeof(Preferences)).Deserialize(file);
                }
                catch (InvalidOperationException) { }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return new Preferences();
        }

        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var file = File.Create(temp))
                    new XmlSerializer(typeof(Preferences)).Serialize(file, this);
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
