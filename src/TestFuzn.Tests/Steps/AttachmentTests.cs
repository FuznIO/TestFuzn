namespace Fuzn.TestFuzn.Tests.Steps;

[TestClass]
[Tags("integration")]
public class AttachmentTests : Test
{
    [Test]
    public async Task Verify_attachments()
    {
        await Scenario()
            .InputData("user1", "user2")
            .Step("Step 1 with no attachment", (context) => { })
            .Step("Step 2 with single attachment", async context =>
            {
                await context.Attach($"TestAttachment1_{context.InputData<string>()}.txt", "This is a test attachment 1 content.");
            })
            .Step("Step 3 with multiple attachment", async context =>
            {
                await context.Attach($"TestAttachment2_{context.InputData<string>()}.txt", "This is a test attachment 2 content.");
                await context.Attach($"TestAttachment3_{context.InputData<string>()}.txt", "This is a test attachment 3 content.");
            });
    }

    [Test]
    [Tags("load")]
    public async Task Verify_attach_is_skipped_in_load_tests()
    {
        var token = Guid.NewGuid().ToString("N");
        var directory = "";
        var attached = 0;

        await Scenario()
            .Step("Attach in a load test", async context =>
            {
                directory = Path.Combine(context.Info.TestSession.TestsResultsDirectory, "Data", "Attachments");
                await context.Attach($"LoadAttachment_{token}.txt", "Never saved.");
                await context.Attach($"LoadAttachment_{token}.bin", new byte[] { 1, 2, 3 });
                Interlocked.Increment(ref attached);
            })
            .Load().Simulations((context, simulations) => simulations.OneTimeLoad(5));

        Assert.AreEqual(5, attached);
        var saved = Directory.Exists(directory) ? Directory.GetFiles(directory, $"*{token}*") : [];
        Assert.AreEqual(0, saved.Length);
    }
}
