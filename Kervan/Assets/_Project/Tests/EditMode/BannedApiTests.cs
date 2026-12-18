using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class BannedApiTests
    {
        private static readonly Regex BannedPattern = new Regex(
            @"(System\.Collections\.Generic|System\.Linq|\b(List|Dictionary|Queue|Stack)\s*<)",
            RegexOptions.Compiled);

        [Test]
        public void CollectionsScripts_DoNotUseBannedApis()
        {
            string dir = Path.Combine(Application.dataPath, "_Project", "Scripts", "Collections");
            Assert.IsTrue(Directory.Exists(dir), $"Collections directory not found: {dir}");

            string[] files = Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories);
            Assert.IsNotEmpty(files, "Expected at least one C# file under Collections.");

            foreach (string file in files)
            {
                string source = File.ReadAllText(file);
                Match match = BannedPattern.Match(source);
                Assert.IsFalse(
                    match.Success,
                    $"Banned API '{match.Value}' found in {Path.GetFileName(file)}.");
            }
        }

        // Gameplay code must use our own collections and sorts (README: Teknik Kurallar).
        private static readonly Regex GameplayBanned = new Regex(
            @"(System\.Linq|\.Sort\s*\(|\bOrderBy|\bnew\s+(Stack|Queue|LinkedList|PriorityQueue|SortedSet|SortedList)\s*<)",
            RegexOptions.Compiled);

        [TestCase("Simulation")]
        [TestCase("Runtime")]
        public void GameplayScripts_DoNotUseBannedApis(string folder)
        {
            string dir = Path.Combine(Application.dataPath, "_Project", "Scripts", folder);
            Assert.IsTrue(Directory.Exists(dir), $"Directory not found: {dir}");

            foreach (string file in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories))
            {
                Match match = GameplayBanned.Match(File.ReadAllText(file));
                Assert.IsFalse(match.Success, $"Banned API '{match.Value}' found in {Path.GetFileName(file)}.");
            }
        }
    }
}
