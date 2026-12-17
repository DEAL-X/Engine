using MiMFa.Core.Resources;
using MiMFa.Engine;
using MiMFa.Engine.Core;
using MiMFa.Engine.Put;
using MiMFa.Engine.Stage;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace MiMFa.Engine
{
    public class Engine : IDisposable
    {
        public IList<StageBase> CompileStages { get; set; }
        public StageBase ExecuteStage { get; set; }

        public Core.Version Version { get; } = new Core.Version(1);

        public Options Options { get; }

        public List<string> Dependencies { get; protected set; } = new List<string>();

        public event LogEventHandler Logged = null;
        public event DependencyEventHandler UsedDependency = null;

        public ResourceProvider Resource { get; set; }
        public Input Input { get; set; }
        public Output Output { get; set; }

        public int LogsCapacity { get; set; } = 1000;
        public List<LogEventArgs> Logs { get; set; } = new List<LogEventArgs>();
        public IEnumerable<LogEventArgs> Subjects => Logs.Where(l => l.Status == LogStatus.Subject);
        public IEnumerable<LogEventArgs> Infos => Logs.Where(l => l.Status == LogStatus.Info);
        public IEnumerable<LogEventArgs> Messages => Logs.Where(l => l.Status == LogStatus.Message);
        public IEnumerable<LogEventArgs> Warnings => Logs.Where(l => l.Status == LogStatus.Warning);
        public IEnumerable<LogEventArgs> Errors => Logs.Where(l => l.Status == LogStatus.Error);


        public bool HasSource => !string.IsNullOrWhiteSpace(Input?.Source);


        public Engine(StageBase[] compileStages, StageBase executeStage, Options options = null, ResourceProvider resourceProvider = null)
        {
            this.CompileStages = new List<StageBase>(compileStages ?? Array.Empty<StageBase>());
            this.ExecuteStage = executeStage ?? new Stage.Stage((i, c) => i);
            this.Options = options ?? new Options();
            this.Resource = resourceProvider ?? new ResourceProvider();
        }
        public virtual void Dispose()
        {
        }

        public Input CreateInput(object value = null)
        {
            if (value == null) return new Input();
            if (value is Input)
                return (Input)value;
            else if (value is string)
                if (
                    !string.IsNullOrWhiteSpace((string)value) &&
                    Regex.IsMatch((string)value, @"(\/)|(\.((d?js)|deal)$)") &&
                    !Path.GetInvalidPathChars().Any(v=>((string)value).Contains(v)) &&
                    Resource.Exists((string)value)
                )
                    return new Input(Resource.GetFileText((string)value), (string)value);
                else return new Input((string)value);
            return new Input((string)value);
        }

        public virtual Output Compile(object value = null) => Compile(CreateInput(value));
        public virtual Output Compile(Input input) => Compile(input.Content, input.Source);
        private string ResolveLocalSourcePath(string source)
        {
            if (string.IsNullOrWhiteSpace(source)) return null;

            if (Uri.TryCreate(source, UriKind.Absolute, out var address))
            {
                if (address.IsFile) return Path.GetFullPath(address.LocalPath);
                if (!string.IsNullOrEmpty(address.Scheme) && address.Scheme.Length > 1)
                    return null;
            }

            // Input.Source is a source locator, not a user-facing address. On POSIX,
            // preserve native absolute source paths here while Normalize("/x") remains
            // application-root-relative for address arguments.
            if (Path.IsPathRooted(source)) return Path.GetFullPath(source);
            return Resource?.Normalize(source);
        }

        private void SetSourceDirectory(string source)
        {
            var localSource = ResolveLocalSourcePath(source);
            if (string.IsNullOrWhiteSpace(localSource)) return;

            var directory = Path.GetDirectoryName(localSource);
            if (!string.IsNullOrWhiteSpace(directory))
                Resource.CurrentDirectory = Path.GetFullPath(directory) + Path.DirectorySeparatorChar;
        }

        public virtual Output Compile(string content, string source)
        {
            string previousDirectory = Resource.CurrentDirectory;
            bool hasSource = !string.IsNullOrWhiteSpace(source);
            bool isfirst = Input == null;
            Input = new Input(content, source);
            if (hasSource) SetSourceDirectory(source);

            object data = Input.Content;
            Output = new Output(null, Input.Source);
            string stageName = null;
            if (isfirst) OnLogged("Compiling is Started", LogStatus.Subject);
            try
            {
                if (hasSource)
                    OnLogged($"Compiling the {Input.Source.Replace(Resource.CurrentDirectory, "." + Path.DirectorySeparatorChar)}", LogStatus.Message);

                foreach (var stage in CompileStages)
                {
                    stageName = stage.GetType().Name;
                    if (isfirst) OnLogged($"{stageName} stage is checking...", LogStatus.Info);
                    data = stage.Transform(data, this);
                    if (isfirst) OnLogged($"{stageName} stage tasks completed. ✔️ ", LogStatus.Info);
                    else OnLogged(" .", null);
                }

                Output.Content = (data ?? string.Empty).ToString();
                if (isfirst) OnLogged("Script compiled successfully! ✔️ ", LogStatus.Success);
                else OnLogged(" ✔️ ", null);
                return Output;
            }
            catch (Exception error)
            {
                if (isfirst) OnLogged($"{stageName} stage is not completed! ❌ ", LogStatus.Error);
                else OnLogged(" ❌ ", null);
                OnLogged(error.Message, LogStatus.Error);
                return Output.Error(error);
            }
            finally
            {
                if (hasSource) Resource.CurrentDirectory = previousDirectory;
                if (isfirst) OnLogged("Compiling is Ended", LogStatus.Subject);
            }
        }

        public virtual object Execute(object value = null) => Execute(CreateInput(value));
        public virtual object Execute(Input input)
        {
            return Execute(Compile(input));
        }
        public virtual object Execute(Output output)
        {
            return Execute(output.Content, output.Source);
        }
        public virtual IEnumerable<object> Execute(params KeyValuePair<string, string>[] pathScripts)
        {
            foreach (var item in pathScripts)
                yield return Execute(item.Value, item.Key);
        }
        public virtual object Execute(string content, string source)
        {
            string root = Resource.CurrentDirectory;
            bool isfirst = string.IsNullOrWhiteSpace(source);
            if (isfirst) OnLogged("Executing is Started", LogStatus.Subject);
            else
            {
                Resource.CurrentDirectory = Path.GetDirectoryName(source).TrimEnd('/', '\\') + Path.DirectorySeparatorChar;
                OnLogged("Source: " + source, LogStatus.Info);
                if(string.IsNullOrEmpty(content)) content = File.ReadAllText(source);
            }
            try
            {
                var res = ExecuteStage.Transform(content, this);
                //var res = ExecuteStage.Transform($"(async function(){{\n{content}\n}})();", this);
                if (isfirst) OnLogged($"Code executed successfully! ✔️ ", LogStatus.Success);
                else OnLogged($" ✔️ ", null);
                return res;
                //return ((System.Threading.Tasks.Task<object>)res).GetAwaiter().GetResult();
            }
            catch (Exception e)
            {
                OnLogged($"Could not execute the {(string.IsNullOrWhiteSpace(source) ?"scripts":"\""+ source + "\" file")}! ❌ ", LogStatus.Error);
                var p = e.GetType().GetProperty("ErrorDetails");
                if (p != null) OnLogged((string)p.GetValue(e), LogStatus.Error);
                else OnLogged(e.Message, LogStatus.Error);
                Output?.Error(e);
                return null;
            }
            finally
            {
                if (isfirst) OnLogged("Executing is Ended", LogStatus.Subject);
                else Resource.CurrentDirectory = root;
            }
        }

        public virtual float Compare(object value1 = null, object value2 = null, string pattern = @"\w+|\W+", RegexOptions options = RegexOptions.None) => Compare(CreateInput(value1), CreateInput(value2), pattern, options);
        public virtual float Compare(Input value1 = null, Input value2 = null, string pattern = @"\w+|\W+", RegexOptions options = RegexOptions.None)
        {
            var m = new List<string>();
            foreach (var item in Regex.Matches(value1.Content, pattern, options))
                m.Add(item + "");
            value1.Content = string.Join("", m);
            m.Clear();
            foreach (var item in Regex.Matches(value2.Content, pattern, options))
                m.Add(item + "");
            value2.Content = string.Join("", m);
            m.Clear();
            if (value1.Content.Length == 0 || value2.Content.Length == 0) return value1.Content == value2.Content ? 1 : 0;
            if (value1.Content.Length > value2.Content.Length)
                return Compare(value2.Content.ToCharArray(), value1.Content.ToCharArray()).Average();
            else
                return Compare(value1.Content.ToCharArray(), value2.Content.ToCharArray()).Average();
        }
        public virtual IEnumerable<float> Compare<T>(T[] part, T[] whole) where T : IComparable
        {
            float m = 1F - 1F * (whole.Length - part.Length) / whole.Length;
            for (int i = 0; i < part.Length; i++)
                for (int j = i; j < whole.Length; j++)
                    if (part[i].Equals(whole[j]))
                    {
                        yield return m;
                        break;
                    }
                    else
                    {
                        float f = 0F;
                        for (int k = j + 1; k < whole.Length; k++)
                            if (part[i].Equals(whole[k]))
                            {
                                f = m - (m * (k - j) / (whole.Length - j));
                                break;
                            }
                        yield return f;
                    }
        }

        public virtual bool UseDependency(Input input, bool force = false)
        {
            if (!force && HasDependency(input.Source)) return false;
            Input inp = Input;
            Output oup = Output;
            int ec = Output.Errors.Count;
            Dependencies.Add(input.Source?.ToLower());
            int ind = Dependencies.Count - 1;
            var o = Execute(input);
            Input = inp;
            Output = oup;
            if (o == null && Output.Errors.Count > ec)
            {
                Dependencies.RemoveRange(ind, Dependencies.Count - ind);
                return false;
            }
            OnUsedDependency(input.Source, o);
            return true;
        }
        public virtual bool HasDependency(string source)
        {
            return Dependencies.Contains(source?.ToLower());
        }

        public void OnUsedDependency(string source, object value = null)
        {
            if (UsedDependency != null) UsedDependency(this, new DependencyEventArgs(source, value));
        }
        public void OnLogged(string message = "", LogStatus? status = LogStatus.Info, DateTime? time = null)
        {
            var log = new LogEventArgs(message, status, time);
            if (log.Status.HasValue)
            {
                Logs.Add(log);
                if (Logs.Count > LogsCapacity) Logs.RemoveAt(0);
            }
            if (Logged != null) Logged(this, log);
        }

    }
}
        public virtual object Execute(string content, string source)
        {
            string previousDirectory = Resource.CurrentDirectory;
            bool isfirst = string.IsNullOrWhiteSpace(source);
            if (!isfirst)
            {
                SetSourceDirectory(source);
                OnLogged("Source: " + source, LogStatus.Info);
            }

            try
            {
                if (!isfirst && string.IsNullOrEmpty(content))
                {
                    var localSource = ResolveLocalSourcePath(source);
                    if (string.IsNullOrWhiteSpace(localSource))
                        throw new NotSupportedException("Executing a remote source address requires its content to be supplied.");
                    content = File.ReadAllText(localSource);
                }

                var result = ExecuteStage.Transform(content, this);
                if (isfirst) OnLogged("Code executed successfully! ✔️ ", LogStatus.Success);
                else OnLogged(" ✔️ ", null);
                return result;
            }
            catch (Exception error)
            {
                OnLogged($"Could not execute the {(isfirst ? "scripts" : "\"" + source + "\" file")}! ❌ ", LogStatus.Error);
                var details = error.GetType().GetProperty("ErrorDetails");
                if (details != null) OnLogged((string)details.GetValue(error), LogStatus.Error);
                else OnLogged(error.Message, LogStatus.Error);
                Output?.Error(error);
                return null;
            }
            finally
            {
                if (!isfirst) Resource.CurrentDirectory = previousDirectory;
                if (isfirst) OnLogged("Executing is Ended", LogStatus.Subject);
            }
        }

        public virtual float Compare(object value1 = null, object value2 = null, string pattern = @"\w+|\W+", RegexOptions options = RegexOptions.None) => Compare(CreateInput(value1), CreateInput(value2), pattern, options);
        public virtual float Compare(Input value1 = null, Input value2 = null, string pattern = @"\w+|\W+", RegexOptions options = RegexOptions.None)
        {
            var m = new List<string>();
            foreach (var item in Regex.Matches(value1.Content, pattern, options))
                m.Add(item + "");
            value1.Content = string.Join("", m);
            m.Clear();
            foreach (var item in Regex.Matches(value2.Content, pattern, options))
                m.Add(item + "");
            value2.Content = string.Join("", m);
            m.Clear();
            if (value1.Content.Length == 0 || value2.Content.Length == 0) return value1.Content == value2.Content ? 1 : 0;
            if (value1.Content.Length > value2.Content.Length)
                return Compare(value2.Content.ToCharArray(), value1.Content.ToCharArray()).Average();
            else
                return Compare(value1.Content.ToCharArray(), value2.Content.ToCharArray()).Average();
        }
        public virtual IEnumerable<float> Compare<T>(T[] part, T[] whole) where T : IComparable
        {
            float m = 1F - 1F * (whole.Length - part.Length) / whole.Length;
            for (int i = 0; i < part.Length; i++)
                for (int j = i; j < whole.Length; j++)
                    if (part[i].Equals(whole[j]))
                    {
                        yield return m;
                        break;
                    }
                    else
                    {
                        float f = 0F;
                        for (int k = j + 1; k < whole.Length; k++)
                            if (part[i].Equals(whole[k]))
                            {
                                f = m - (m * (k - j) / (whole.Length - j));
                                break;
                            }
                        yield return f;
                    }
        }

        public virtual bool UseDependency(Input input, bool force = false)
        {
            if (!force && HasDependency(input.Source)) return false;
            Input inp = Input;
            Output oup = Output;
            int ec = Output.Errors.Count;
            Dependencies.Add(input.Source?.ToLower());
            int ind = Dependencies.Count - 1;
            var o = Execute(input);
            Input = inp;
            Output = oup;
            if (o == null && Output.Errors.Count > ec)
            {
                Dependencies.RemoveRange(ind, Dependencies.Count - ind);
                return false;
            }
            OnUsedDependency(input.Source, o);
            return true;
        }
        public virtual bool HasDependency(string source)
        {
            return Dependencies.Contains(source?.ToLower());
        }

        public void OnUsedDependency(string source, object value = null)
        {
            if (UsedDependency != null) UsedDependency(this, new DependencyEventArgs(source, value));
        }
        public void OnLogged(string message = "", LogStatus? status = LogStatus.Info, DateTime? time = null)
        {
            var log = new LogEventArgs(message, status, time);
            if (log.Status.HasValue)
            {
                Logs.Add(log);
                if (Logs.Count > LogsCapacity) Logs.RemoveAt(0);
            }
            if (Logged != null) Logged(this, log);
        }

    }
}
