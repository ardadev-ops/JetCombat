using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace JetWars.Tests
{
    /// <summary>Runs all tests from the JetWars menu and writes a short summary to the console.</summary>
    public static class TestMenu
    {
        [MenuItem("JetWars/Run Tests")]
        public static void RunAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[JetWars] Tests skipped: stop Play mode first.");
                return;
            }
            TestRunnerApi api = ScriptableObject.CreateInstance<TestRunnerApi>();
            Reporter reporter = new Reporter(api);
            api.RegisterCallbacks(reporter);
            api.Execute(new ExecutionSettings(new Filter { testMode = TestMode.EditMode, assemblyNames = new[] { "JetWars.Tests" } }));
        }

        private sealed class Reporter : ICallbacks
        {
            private readonly TestRunnerApi _api;

            public Reporter(TestRunnerApi api)
            {
                _api = api;
            }

            public void RunStarted(ITestAdaptor tests) { }
            public void TestStarted(ITestAdaptor test) { }

            public void TestFinished(ITestResultAdaptor result)
            {
                if (!result.HasChildren && result.TestStatus == TestStatus.Failed)
                {
                    Debug.LogError("[JetWars] Test failed: " + result.FullName + "\n" + result.Message);
                }
            }

            public void RunFinished(ITestResultAdaptor result)
            {
                string summary = "[JetWars] Tests finished: " + result.PassCount + " passed, " + result.FailCount + " failed.";
                if (result.FailCount > 0) Debug.LogError(summary);
                else Debug.Log(summary);
                _api.UnregisterCallbacks(this);
            }
        }
    }
}
