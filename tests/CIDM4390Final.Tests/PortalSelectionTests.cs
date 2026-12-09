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
}
