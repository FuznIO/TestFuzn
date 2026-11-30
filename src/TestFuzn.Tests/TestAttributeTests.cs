using Fuzn.TestFuzn.Internals.Utils;

namespace Fuzn.TestFuzn.Tests;

[TestClass]
[Tags("integration")]
public class TestAttributeTests : Test
{
    [Test(Name = "Custom test name")]
    public async Task Name_from_attribute_is_used_as_test_name()
    {
        await Scenario().Step("Step 1", (context) => { });

        Assert.AreEqual("Custom test name", TestInfo.Name);
    }

    [Test]
    public async Task Method_name_is_used_as_test_name_without_attribute_name()
    {
        await Scenario().Step("Step 1", (context) => { });

        Assert.AreEqual("Method_name_is_used_as_test_name_without_attribute_name", TestInfo.Name);
    }

    [Test]
    public async Task Group_is_the_full_class_name()
    {
        await Scenario().Step("Step 1", (context) => { });

        Assert.AreEqual("Fuzn.TestFuzn.Tests.TestAttributeTests", TestInfo.Group.Name);
    }

    [Test]
    public async Task Underscores_show_as_spaces_only_on_screen()
    {
        await Scenario().Step("Step 1", (context) => { });

        Assert.AreEqual("Get order returns 200", DisplayText.Readable("Get_order_returns_200"));
        Assert.AreEqual("Keeps snake_case in a sentence", DisplayText.Readable("Keeps snake_case in a sentence"));
        Assert.AreEqual("", DisplayText.Readable(null));
    }

    [Test]
    public async Task Reports_hide_Tests_and_Test_at_the_end_of_group_levels()
    {
        await Scenario().Step("Step 1", (context) => { });

        Assert.AreEqual("MyApp.Api.Order", DisplayText.Group("MyApp.Tests.Api.OrderTests"));
        Assert.AreEqual("MyApp.Checkout.Payment", DisplayText.Group("MyApp.Checkout+PaymentTest"));
        Assert.AreEqual("MyApp.Contest", DisplayText.Group("MyApp.Contest"));
        Assert.AreEqual("Tests", DisplayText.Group("Tests"));
    }
}
