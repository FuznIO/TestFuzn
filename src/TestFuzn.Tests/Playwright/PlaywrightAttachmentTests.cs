using Fuzn.TestFuzn.Plugins.Playwright;
using Microsoft.Playwright;

namespace Fuzn.TestFuzn.Tests.Playwright;

[TestClass]
[Tags("integration")]
public class PlaywrightAttachmentTests : Test
{
    private const string TestWebApp = "https://localhost:7058/";
    private const int Width = 1280;
    private const int Height = 720;

    [Test]
    public async Task Verify_the_menu_opens_Products_and_Home_with_a_screenshot_of_each_page()
    {
        IPage page = null!;

        await Scenario()
            .Step("Sign in", async context =>
            {
                page = await context.CreateBrowserPage(configureBrowserContext: options =>
                    options.ViewportSize = new ViewportSize { Width = Width, Height = Height });
                await page.GotoAsync(TestWebApp);
                await AttachScreenshot(context, page, "login.png");
                await SignIn(page);
                await AttachScreenshot(context, page, "signed-in.png");
            })
            .Step("Open Products from the menu", async context =>
            {
                await Open(page, "Products");
                await AttachScreenshot(context, page, "products.png");
            })
            .Step("Open Home from the menu", async context =>
            {
                await Open(page, "Home");
                await AttachScreenshot(context, page, "home.png");
            });
    }

    [Test]
    public async Task Verify_the_menu_opens_Products_and_Home_with_a_video_of_the_navigation()
    {
        IPage page = null!;
        var videos = Path.Combine(Path.GetTempPath(), $"testfuzn-video-{Guid.NewGuid():N}");

        try
        {
            await Scenario()
                .Step("Sign in", async context =>
                {
                    page = await context.CreateBrowserPage(configureBrowserContext: options =>
                    {
                        options.ViewportSize = new ViewportSize { Width = Width, Height = Height };
                        options.RecordVideoDir = videos;
                        options.RecordVideoSize = new RecordVideoSize { Width = Width, Height = Height };
                    });
                    await page.GotoAsync(TestWebApp);
                    await SignIn(page);
                })
                .Step("Open Products from the menu", async context => await Open(page, "Products"))
                .Step("Open Home from the menu", async context => await Open(page, "Home"))
                .Step("Attach the video", async context =>
                {
                    await page.Context.CloseAsync();
                    await using var video = File.OpenRead(await page.Video!.PathAsync());
                    await context.Attach("navigation.webm", video);
                });
        }
        finally
        {
            if (Directory.Exists(videos)) Directory.Delete(videos, recursive: true);
        }
    }

    private static async Task SignIn(IPage page)
    {
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Enter username" }).FillAsync("admin");
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Enter password" }).FillAsync("admin123");
        await page.GetByRole(AriaRole.Button, new() { Name = "Login" }).ClickAsync();
        await Microsoft.Playwright.Assertions.Expect(page.Locator("#user-display-name")).ToHaveTextAsync("Administrator");
    }

    private static async Task Open(IPage page, string name)
    {
        await page.GetByRole(AriaRole.Link, new() { Name = name, Exact = true }).ClickAsync();
        await Microsoft.Playwright.Assertions.Expect(page).ToHaveTitleAsync($"{name} - TestWebApp");
    }

    private static async Task AttachScreenshot(IterationContext context, IPage page, string fileName) =>
        await context.Attach(fileName, await page.ScreenshotAsync(new PageScreenshotOptions { Type = ScreenshotType.Png }));
}
