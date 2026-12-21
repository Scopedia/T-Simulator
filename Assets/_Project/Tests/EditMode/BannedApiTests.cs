using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace TSim.Tests
{
    /// <summary>
    /// Kural: "Write your own collections". Oyun kodunda yasak koleksiyon ve siralama cagrilarini
    /// arar; bulursa dosya ve satiri yazip testi kirmizi yapar. Yorum satirlari sayilmaz.
    /// </summary>
    public class BannedApiTests
    {
        private static readonly (string pattern, string name)[] Banned =
        {
            (@"(?<![A-Za-z0-9_])Stack<", "Stack<T>"),
            (@"(?<![A-Za-z0-9_])Queue<", "Queue<T>"),
            (@"(?<![A-Za-z0-9_])LinkedList<", "LinkedList<T>"),
            (@"(?<![A-Za-z0-9_])PriorityQueue<", "PriorityQueue<T>"),
            (@"(?<![A-Za-z0-9_])SortedSet<|SortedList<|SortedDictionary<", "Sirali koleksiyon"),
            (@"\.Sort\s*\(", "List.Sort / Array.Sort"),
            (@"\bOrderBy(Descending)?\s*\(|\bThenBy\s*\(", "OrderBy"),
            (@"using\s+System\.Linq", "LINQ"),
        };

        [Test]
        public void GameplayCode_UsesNoBannedApis()
        {
            string root = Path.Combine(Application.dataPath, "_Project", "Scripts");
            var found = new System.Text.StringBuilder();
            foreach (var file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                var lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    string code = StripComment(lines[i]);
                    foreach (var (pattern, name) in Banned)
                        if (Regex.IsMatch(code, pattern))
                            found.AppendLine($"{Path.GetFileName(file)}:{i + 1}  {name}  ->  {lines[i].Trim()}");
                }
            }
            Assert.IsEmpty(found.ToString(), "Yasak API kullanimi:\n" + found);
        }

        // Çekirdek (Collections + Simulation) .NET koleksiyonu da kullanmaz: hepsi kendi yapılarımız.
        // (Runtime'daki WorldBuilder haritayı bir kez kurarken List kullanıyor: bilinen teknik borç.)
        private static readonly string CoreBcl = @"(?<![A-Za-z0-9_])(List|Dictionary|HashSet)<";

        [Test]
        public void CoreCode_UsesOnlyOwnCollections()
        {
            var found = new System.Text.StringBuilder();
            foreach (string dir in new[] { "Collections", "Simulation" })
            {
                string root = Path.Combine(Application.dataPath, "_Project", "Scripts", dir);
                foreach (var file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
                {
                    var lines = File.ReadAllLines(file);
                    for (int i = 0; i < lines.Length; i++)
                        if (Regex.IsMatch(StripComment(lines[i]), CoreBcl))
                            found.AppendLine($"{Path.GetFileName(file)}:{i + 1}  ->  {lines[i].Trim()}");
                }
            }
            Assert.IsEmpty(found.ToString(), "Çekirdekte .NET koleksiyonu:\n" + found);
        }

        [Test]
        public void Scanner_CatchesBannedCall()
        {
            // Tarayicinin kendisi calisiyor mu? Ornek yasak satirlar yakalanmali, bizimkiler yakalanmamali.
            Assert.IsTrue(IsBanned("var q = new Queue<int>();"));
            Assert.IsTrue(IsBanned("items.Sort();"));
            Assert.IsFalse(IsBanned("var q = new RingQueue<int>();"));
            Assert.IsFalse(IsBanned("var s = new ArrayStack<int>(8);"));
            Assert.IsFalse(IsBanned("// List.Sort yasak"));
        }

        private static bool IsBanned(string line)
        {
            string code = StripComment(line);
            foreach (var (pattern, _) in Banned)
                if (Regex.IsMatch(code, pattern)) return true;
            return false;
        }

        private static string StripComment(string line)
        {
            int c = line.IndexOf("//", System.StringComparison.Ordinal);
            return c >= 0 ? line.Substring(0, c) : line;
        }
    }
}
