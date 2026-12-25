using System.Net;
using My_Life_Admin.Endpoints;

namespace MyLife_Admin.Tests.Endpoints;

public class AuthRateLimitingTests
{
    [Theory]
    [InlineData("203.0.113.5", "::ffff:203.0.113.5", true)]
    [InlineData("203.0.113.5", "203.0.113.6", false)]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:2:ffff::9", true)]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:3::1", false)]
    public void GetClientKey_GroupsAddressesOfTheSameClient(string first, string second, bool same)
    {
        var equal = AuthRateLimiting.GetClientKey(IPAddress.Parse(first)) ==
            AuthRateLimiting.GetClientKey(IPAddress.Parse(second));

        Assert.Equal(same, equal);
    }
}
