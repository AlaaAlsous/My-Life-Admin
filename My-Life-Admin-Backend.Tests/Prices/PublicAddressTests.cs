using System.Net;
using My_Life_Admin.Prices;

namespace MyLife_Admin.Tests.Prices;

public class PublicAddressTests
{
    [Theory]
    [InlineData("8.8.8.8", true)]
    [InlineData("172.32.0.1", true)]
    [InlineData("127.0.0.1", false)]
    [InlineData("10.0.1.5", false)]
    [InlineData("172.17.0.1", false)]
    [InlineData("192.168.0.53", false)]
    [InlineData("169.254.169.254", false)]
    [InlineData("100.100.1.1", false)]
    [InlineData("0.0.0.0", false)]
    [InlineData("255.255.255.255", false)]
    [InlineData("::1", false)]
    [InlineData("::ffff:192.168.0.53", false)]
    [InlineData("2001:4860:4860::8888", false)]
    public void IsAllowed_OnlyPublicIPv4(string address, bool expected)
    {
        Assert.Equal(expected, PublicAddress.IsAllowed(IPAddress.Parse(address)));
    }
}
