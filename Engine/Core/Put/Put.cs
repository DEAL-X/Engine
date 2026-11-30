using System;

namespace MiMFa.Engine.Put
{
    public abstract class Put
    {
        public string Content { 
            get
            {
                if (!string.IsNullOrWhiteSpace(Source))
                    return System.IO.File.ReadAllText(Source);
                return _Content;
            }
            set
            {
                if (!string.IsNullOrWhiteSpace(Source))
                    System.IO.File.WriteAllText(Source, value);
                else _Content = value;
            }
        }
        private string _Content;

        public string Source { get; set; }

        public Put(string content = "", string source = null)
        {
            Source = source;
            _Content = content;
        }
    }
}
