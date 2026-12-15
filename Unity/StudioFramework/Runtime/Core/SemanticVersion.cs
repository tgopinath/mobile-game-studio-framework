using System;

namespace Studio.Core
{
    /// <summary>
    /// Semantic Versioning 2.0.0 value (MAJOR.MINOR.PATCH[-PRERELEASE][+BUILD]).
    /// Precedence follows semver.org §11; build metadata is ignored for ordering and equality.
    /// </summary>
    public readonly struct SemanticVersion : IComparable<SemanticVersion>, IEquatable<SemanticVersion>
    {
        public readonly int Major;
        public readonly int Minor;
        public readonly int Patch;
        public readonly string PreRelease; // empty when none
        public readonly string Build;      // empty when none

        public SemanticVersion(int major, int minor, int patch, string preRelease = "", string build = "")
        {
            if (major < 0 || minor < 0 || patch < 0) throw new ArgumentOutOfRangeException(nameof(major), "Version parts must be non-negative.");
            Major = major; Minor = minor; Patch = patch;
            PreRelease = preRelease ?? string.Empty;
            Build = build ?? string.Empty;
        }

        public bool IsPreRelease => PreRelease.Length > 0;

        public static SemanticVersion Parse(string text)
        {
            if (TryParse(text, out var v)) return v;
            throw new FormatException($"'{text}' is not a valid semantic version.");
        }

        public static bool TryParse(string text, out SemanticVersion version)
        {
            version = default;
            if (string.IsNullOrWhiteSpace(text)) return false;
            text = text.Trim();
            if (text[0] == 'v' || text[0] == 'V') text = text.Substring(1); // accept git-tag style "v1.2.3"

            string build = string.Empty, pre = string.Empty;
            int plus = text.IndexOf('+');
            if (plus >= 0)
            {
                build = text.Substring(plus + 1);
                text = text.Substring(0, plus);
                if (!ValidIdentifiers(build, numericNoLeadingZero: false)) return false;
            }
            int dash = text.IndexOf('-');
            if (dash >= 0)
            {
                pre = text.Substring(dash + 1);
                text = text.Substring(0, dash);
                if (!ValidIdentifiers(pre, numericNoLeadingZero: true)) return false;
            }
            var parts = text.Split('.');
            if (parts.Length != 3) return false;
            if (!TryCore(parts[0], out int major) || !TryCore(parts[1], out int minor) || !TryCore(parts[2], out int patch)) return false;
            version = new SemanticVersion(major, minor, patch, pre, build);
            return true;
        }

        /// <summary>
        /// True when this (running) version can serve a consumer built against <paramref name="required"/>:
        /// same major, not older, and for 0.x releases also the same minor (0.x minors may break).
        /// </summary>
        public bool IsCompatibleWith(SemanticVersion required)
        {
            if (Major != required.Major) return false;
            if (Major == 0 && Minor != required.Minor) return false;
            return CompareTo(required) >= 0;
        }

        public int CompareTo(SemanticVersion other)
        {
            int c = Major.CompareTo(other.Major); if (c != 0) return c;
            c = Minor.CompareTo(other.Minor); if (c != 0) return c;
            c = Patch.CompareTo(other.Patch); if (c != 0) return c;
            return ComparePreRelease(PreRelease, other.PreRelease);
        }

        public bool Equals(SemanticVersion other) => CompareTo(other) == 0;
        public override bool Equals(object obj) => obj is SemanticVersion v && Equals(v);
        public override int GetHashCode()
        {
            unchecked { return (((Major * 397) ^ Minor) * 397 ^ Patch) * 397 ^ PreRelease.GetHashCode(); }
        }

        public static bool operator ==(SemanticVersion a, SemanticVersion b) => a.Equals(b);
        public static bool operator !=(SemanticVersion a, SemanticVersion b) => !a.Equals(b);
        public static bool operator <(SemanticVersion a, SemanticVersion b) => a.CompareTo(b) < 0;
        public static bool operator >(SemanticVersion a, SemanticVersion b) => a.CompareTo(b) > 0;
        public static bool operator <=(SemanticVersion a, SemanticVersion b) => a.CompareTo(b) <= 0;
        public static bool operator >=(SemanticVersion a, SemanticVersion b) => a.CompareTo(b) >= 0;

        public override string ToString()
        {
            var s = $"{Major}.{Minor}.{Patch}";
            if (PreRelease.Length > 0) s += "-" + PreRelease;
            if (Build.Length > 0) s += "+" + Build;
            return s;
        }

        private static bool TryCore(string s, out int value)
        {
            value = 0;
            if (s.Length == 0 || (s.Length > 1 && s[0] == '0')) return false;
            foreach (char ch in s) if (ch < '0' || ch > '9') return false;
            return int.TryParse(s, out value);
        }

        private static bool ValidIdentifiers(string s, bool numericNoLeadingZero)
        {
            if (s.Length == 0) return false;
            foreach (var id in s.Split('.'))
            {
                if (id.Length == 0) return false;
                bool numeric = true;
                foreach (char ch in id)
                {
                    bool digit = ch >= '0' && ch <= '9';
                    bool alpha = (ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z') || ch == '-';
                    if (!digit && !alpha) return false;
                    if (!digit) numeric = false;
                }
                if (numericNoLeadingZero && numeric && id.Length > 1 && id[0] == '0') return false;
            }
            return true;
        }

        private static int ComparePreRelease(string a, string b)
        {
            if (a.Length == 0 && b.Length == 0) return 0;
            if (a.Length == 0) return 1;  // release > pre-release
            if (b.Length == 0) return -1;
            var x = a.Split('.');
            var y = b.Split('.');
            for (int i = 0; i < Math.Min(x.Length, y.Length); i++)
            {
                bool xn = long.TryParse(x[i], out long xv);
                bool yn = long.TryParse(y[i], out long yv);
                int c;
                if (xn && yn) c = xv.CompareTo(yv);
                else if (xn) c = -1;          // numeric identifiers sort before alphanumeric
                else if (yn) c = 1;
                else c = string.CompareOrdinal(x[i], y[i]);
                if (c != 0) return c;
            }
            return x.Length.CompareTo(y.Length);
        }
    }
}
