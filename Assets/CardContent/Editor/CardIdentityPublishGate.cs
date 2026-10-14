using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace FYP.CardContent.Editor
{
    internal static class CardIdentityPublishGate
    {
        internal static void ValidateProductionCatalogs(string projectRoot)
        {
            string root = Path.GetFullPath(projectRoot);
            string python = Environment.GetEnvironmentVariable("FYP_PYTHON");
            if (string.IsNullOrWhiteSpace(python))
                python = "python";

            string script = Path.Combine(
                root, "Assets", "Resources", "UA-Cards", "card_identity.py");
            string cloud = Path.Combine(
                root, "Assets", "Resources", "UA-Cards", "ua_cards_cloud.json");
            string unity = Path.Combine(
                root, "Assets", "Resources", "UA-Cards", "ua_cards_unity.json");
            string mirror = Path.Combine(
                root,
                "Assets",
                "RemoteContent",
                "UA-Cards",
                "data",
                "ua_cards_unity.json");
            string resolutions = Path.Combine(
                root,
                "Assets",
                "CardContent",
                "Editor",
                "card-identity-resolutions.json");

            CardContentGroupConfigurator.ValidateDataMirror(unity, mirror);

            var startInfo = new ProcessStartInfo
            {
                FileName = python,
                Arguments =
                    Quote(script) + " validate-pair --cloud " + Quote(cloud) +
                    " --unity " + Quote(unity) +
                    " --resolutions " + Quote(resolutions),
                WorkingDirectory = root,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            try
            {
                using (Process process = Process.Start(startInfo))
                {
                    if (process == null)
                        throw new InvalidOperationException(
                            "Card identity validation process did not start.");

                    Task<string> standardOutput =
                        process.StandardOutput.ReadToEndAsync();
                    Task<string> standardError =
                        process.StandardError.ReadToEndAsync();
                    process.WaitForExit();
                    Task.WaitAll(standardOutput, standardError);
                    if (process.ExitCode != 0)
                    {
                        string report =
                            (standardOutput.Result + Environment.NewLine +
                             standardError.Result).Trim();
                        throw new InvalidOperationException(
                            "Card identity validation failed with exit code " +
                            process.ExitCode + "." +
                            (report.Length == 0
                                ? string.Empty
                                : Environment.NewLine + report));
                    }
                }
            }
            catch (InvalidOperationException)
            {
                throw;
            }
            catch (Exception exception)
            {
                throw new InvalidOperationException(
                    "Unable to run card identity validation with " + python + ".",
                    exception);
            }
        }

        private static string Quote(string value)
        {
            return "\"" + value.Replace("\"", "\\\"") + "\"";
        }
    }
}
