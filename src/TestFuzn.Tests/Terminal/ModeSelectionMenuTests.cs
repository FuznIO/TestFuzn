using Fuzn.TestFuzn.Internals;
using Fuzn.TestFuzn.Internals.Terminal;

namespace Fuzn.TestFuzn.Tests.Terminal;

[TestClass]
[Tags("unit")]
public class ModeSelectionMenuTests : Test
{
    private static ConsoleKeyInfo Key(ConsoleKey key)
    {
        return new ConsoleKeyInfo('\0', key, false, false, false);
    }

    [Test]
    public async Task Verify_the_mode_menu_starts_on_the_given_mode_and_arrows_pick_another()
    {
        await Scenario()
            .Step("The cursor starts on the given mode; arrows move and stop at the ends; Enter selects, Esc quits", context =>
            {
                var state = new ModeSelectionMenuState(RunMode.All, RunMode.Cluster);
                Assert.AreSame(RunMode.Cluster, state.Mode);

                Assert.AreEqual(TestSelectionMenuOutcome.Open, state.HandleKey(Key(ConsoleKey.UpArrow)));
                Assert.AreSame(RunMode.LocalCockpitSave, state.Mode);
                state.HandleKey(Key(ConsoleKey.Home));
                state.HandleKey(Key(ConsoleKey.UpArrow));
                Assert.AreSame(RunMode.Local, state.Mode);
                state.HandleKey(Key(ConsoleKey.End));
                state.HandleKey(Key(ConsoleKey.DownArrow));
                Assert.AreSame(RunMode.All[^1], state.Mode);

                Assert.AreEqual(TestSelectionMenuOutcome.Open, state.HandleKey(new ConsoleKeyInfo('a', ConsoleKey.A, false, false, false)));
                Assert.AreEqual(TestSelectionMenuOutcome.TestSelected, state.HandleKey(Key(ConsoleKey.Enter)));
                Assert.AreEqual(TestSelectionMenuOutcome.Quit, state.HandleKey(Key(ConsoleKey.Escape)));
            })
            .Step("The screen shows the test name and every mode with its description, the current one marked", context =>
            {
                var state = new ModeSelectionMenuState(RunMode.All, RunMode.Local);
                var lines = ModeSelectionMenuLayout.Render(state, "A.Tests.Peak", 120, 40, ColorMode.None).Select(line => line.Text.TrimEnd()).ToList();

                Assert.AreEqual(40, lines.Count);
                Assert.AreEqual("Select a mode", lines[0]);
                Assert.AreEqual("A.Tests.Peak", lines[1]);
                foreach (var mode in RunMode.All)
                    Assert.IsTrue(lines.Any(text => text.Contains(mode.Name + " ") && text.EndsWith(mode.Description)), mode.Name);
                Assert.IsTrue(lines.Any(text => text.StartsWith("▸ local ")));
                Assert.Contains("enter run", lines[^1]);
                Assert.Contains("esc quit", lines[^1]);
            });
    }
}
