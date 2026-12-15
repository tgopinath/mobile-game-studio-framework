using NUnit.Framework;

namespace Studio.Core.Tests
{
    public class SemanticVersionTests
    {
        [TestCase("1.2.3", 1, 2, 3, "", "")]
        [TestCase("v0.1.0", 0, 1, 0, "", "")]
        [TestCase("2.0.0-rc.1+build.7", 2, 0, 0, "rc.1", "build.7")]
        public void Parses_valid_versions(string text, int major, int minor, int patch, string pre, string build)
        {
            var v = SemanticVersion.Parse(text);
            Assert.AreEqual(major, v.Major);
            Assert.AreEqual(minor, v.Minor);
            Assert.AreEqual(patch, v.Patch);
            Assert.AreEqual(pre, v.PreRelease);
            Assert.AreEqual(build, v.Build);
        }

        [TestCase("")]
        [TestCase("1.2")]
        [TestCase("1.2.3.4")]
        [TestCase("01.2.3")]
        [TestCase("1.2.3-01")]
        [TestCase("1.2.3-")]
        [TestCase("1.2.x")]
        public void Rejects_invalid_versions(string text)
        {
            Assert.IsFalse(SemanticVersion.TryParse(text, out _));
        }

        [Test]
        public void Orders_by_semver_precedence()
        {
            // Sequence from semver.org §11.
            var ordered = new[]
            {
                "1.0.0-alpha", "1.0.0-alpha.1", "1.0.0-alpha.beta", "1.0.0-beta",
                "1.0.0-beta.2", "1.0.0-beta.11", "1.0.0-rc.1", "1.0.0", "1.0.1", "1.1.0", "2.0.0",
            };
            for (int i = 1; i < ordered.Length; i++)
                Assert.IsTrue(SemanticVersion.Parse(ordered[i - 1]) < SemanticVersion.Parse(ordered[i]), $"{ordered[i - 1]} < {ordered[i]}");
        }

        [Test]
        public void Build_metadata_does_not_affect_equality()
        {
            Assert.AreEqual(SemanticVersion.Parse("1.0.0+a"), SemanticVersion.Parse("1.0.0+b"));
        }

        [TestCase("1.4.0", "1.2.0", true)]
        [TestCase("1.2.0", "1.4.0", false)]
        [TestCase("2.0.0", "1.9.0", false)]
        [TestCase("0.2.1", "0.2.0", true)]
        [TestCase("0.3.0", "0.2.0", false)] // 0.x minors may break
        public void Compatibility_rules(string running, string required, bool expected)
        {
            Assert.AreEqual(expected, SemanticVersion.Parse(running).IsCompatibleWith(SemanticVersion.Parse(required)));
        }

        [Test]
        public void FrameworkInfo_reports_its_own_version_as_compatible()
        {
            Assert.IsTrue(FrameworkInfo.EnsureCompatible(FrameworkInfo.VersionString).IsSuccess);
            Assert.IsFalse(FrameworkInfo.EnsureCompatible("not-a-version").IsSuccess);
        }
    }
}
