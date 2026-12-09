using CIDM4390Final.Auth;
using CIDM4390Final.Domain;

namespace CIDM4390Final.Tests;

public class PortalSelectionTests
{
    [Fact]
    public void Admin_is_sent_to_the_Admin_Portal() =>
        Assert.Equal(Portal.Admin, PortalSelection.PortalFor(Role.Admin));

    [Fact]
    public void Standard_is_sent_to_the_User_Portal() =>
        Assert.Equal(Portal.User, PortalSelection.PortalFor(Role.Standard));

    [Fact]
    public void No_Role_has_no_Portal() =>
        Assert.Null(PortalSelection.PortalFor(null));

    [Theory]
    [InlineData(Role.Admin, Portal.Admin, true)]
    [InlineData(Role.Admin, Portal.User, false)]
    [InlineData(Role.Standard, Portal.User, true)]
    [InlineData(Role.Standard, Portal.Admin, false)]
    [InlineData(null, Portal.Admin, false)]
    [InlineData(null, Portal.User, false)]
    public void Each_Role_may_open_only_its_own_Portal(Role? role, Portal portal, bool expected) =>
        Assert.Equal(expected, PortalSelection.MayOpen(role, portal));

    [Theory]
    [InlineData("/Admin", Portal.Admin)]
    [InlineData("/Admin/", Portal.Admin)]
    [InlineData("/Admin/Index", Portal.Admin)]
    [InlineData("/admin/index?tab=1", Portal.Admin)]
    [InlineData("/Admin#top", Portal.Admin)]
    [InlineData("/User", Portal.User)]
    [InlineData("/User/Index?tab=1#top", Portal.User)]
    [InlineData("/USER", Portal.User)]
    public void A_local_URL_under_a_Portals_folder_belongs_to_that_Portal(string url, Portal expected) =>
        Assert.Equal(expected, PortalSelection.PortalAt(url));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/")]
    [InlineData("/Privacy")]
    [InlineData("/Users")]
    [InlineData("/Administrator/Index")]
    [InlineData("/0")]
    [InlineData("/1/Index")]
    [InlineData("User/Index")]
    [InlineData("x/User")]
    [InlineData("~/User")]
    [InlineData("https://evil.example/User")]
    [InlineData("http://localhost/User")]
    [InlineData("//evil.example/User")]
    [InlineData("/\\evil.example/User")]
    [InlineData("\\\\evil.example/User")]
    [InlineData("/User\\..\\Admin")]
    [InlineData("/User/../Admin")]
    [InlineData("/User/./Index")]
    [InlineData("/User/%2e%2e/Admin")]
    [InlineData("/User/%2E%2E/Admin")]
    [InlineData("/User%2f..%2fAdmin")]
    [InlineData("/User\r\nSet-Cookie: x=1")]
    [InlineData(" /User")]
    [InlineData("/User?q=\u00e9")]
    [InlineData("/User#\u00e9")]
    public void Anything_else_belongs_to_no_Portal(string? url) =>
        Assert.Null(PortalSelection.PortalAt(url));

    [Theory]
    [InlineData(Portal.Admin)]
    [InlineData(Portal.User)]
    public void Each_Portals_Dashboard_URL_belongs_to_that_Portal(Portal portal) =>
        Assert.Equal(portal, PortalSelection.PortalAt(PortalPaths.Dashboard(portal)));
}
