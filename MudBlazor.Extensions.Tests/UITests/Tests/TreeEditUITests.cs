using FluentAssertions;
using Microsoft.Playwright;

namespace MudBlazor.Extensions.Tests.UITests.Tests;

/// <summary>
/// MudExTreeEdit in a browser: in the default view the nodes are tree items whose aria-expanded is what the tree
/// shows, their children are visible and clickable while open, and the arrow keys open and close them.
/// </summary>
[Collection(PlaywrightFixture.PlaywrightCollection)]
public class TreeEditUITests : BaseUITest
{
    protected override Browser? TargetBrowser => Browser.Chromium;

    public TreeEditUITests(PlaywrightFixture playwrightFixture) : base(playwrightFixture)
    { }

    private static ILocator Tree(IPage page) => page.GetByRole(AriaRole.Tree).First;

    private static ILocator Item(IPage page, string name) => Tree(page).GetByRole(AriaRole.Treeitem, new() { Name = name, Exact = true });

    private static ILocator ExpandButton(IPage page, string name)
        => Item(page, name).Locator("xpath=ancestor::div[contains(@class,'mud-treeview-item-content')][1]").Locator(".mud-treeview-item-arrow button");

    [Fact]
    public async Task A_group_says_whether_it_is_open_and_its_children_are_visible_and_clickable_while_it_is()
    {
        await Test($"{Url}/tree-edit", async page =>
        {
            await Item(page, "Installation").WaitForAsync(new() { State = WaitForSelectorState.Visible, Timeout = 60000 });
            var group = Item(page, "Getting started");
            (await group.GetAttributeAsync("aria-expanded")).Should().Be("true");
            (await Item(page, "Installation").GetAttributeAsync("aria-level")).Should().Be("2");

            // a click without force: the node is there and nothing lies over it
            await Item(page, "Installation").ClickAsync();
            await Assertions.Expect(Item(page, "Installation")).ToHaveAttributeAsync("aria-selected", "true");

            await ExpandButton(page, "Getting started").ClickAsync();
            await Assertions.Expect(group).ToHaveAttributeAsync("aria-expanded", "false");
            await Assertions.Expect(ExpandButton(page, "Getting started")).ToHaveAttributeAsync("aria-expanded", "false");
            await Assertions.Expect(Item(page, "Installation")).ToBeHiddenAsync();

            await group.FocusAsync();
            await page.Keyboard.PressAsync("ArrowRight");
            await Assertions.Expect(group).ToHaveAttributeAsync("aria-expanded", "true");
            await Assertions.Expect(Item(page, "Installation")).ToBeVisibleAsync();

            // Right again goes into the group, Left back out and then closes it
            await page.Keyboard.PressAsync("ArrowRight");
            await Assertions.Expect(Item(page, "Installation")).ToBeFocusedAsync();
            await page.Keyboard.PressAsync("ArrowLeft");
            await Assertions.Expect(group).ToBeFocusedAsync();
            await page.Keyboard.PressAsync("ArrowLeft");
            await Assertions.Expect(group).ToHaveAttributeAsync("aria-expanded", "false");
            await Assertions.Expect(Item(page, "Installation")).ToBeHiddenAsync();
        });
    }
}
