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
    }
}
