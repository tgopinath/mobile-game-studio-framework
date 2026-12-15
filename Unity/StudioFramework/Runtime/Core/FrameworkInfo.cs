namespace Studio.Core
{
    /// <summary>Identity of the framework build a game is running against.</summary>
    public static class FrameworkInfo
    {
        /// <summary>Must match package.json "version". CI (Automation/validate.mjs) fails if they drift.</summary>
        public const string VersionString = "0.3.0";

        public static readonly SemanticVersion Version = SemanticVersion.Parse(VersionString);

        /// <summary>
        /// Lets a game declare the framework version it was built and tested against and fail fast
        /// (with a clear message) instead of misbehaving on an incompatible framework.
        /// </summary>
        public static Result EnsureCompatible(string requiredVersion)
        {
            if (!SemanticVersion.TryParse(requiredVersion, out var required))
                return Result.Fail("framework.version.invalid", $"'{requiredVersion}' is not a semantic version.");
            return Version.IsCompatibleWith(required)
                ? Result.Ok()
                : Result.Fail("framework.version.incompatible",
                    $"Game requires framework {required}; running {Version}.");
        }
    }
}
