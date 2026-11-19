using ServiceDesk.Domain;
using ServiceDesk.Infrastructure.StaticData;
using Xunit;

namespace ServiceDesk.Tests.Features.Tickets.Status;

public sealed class TicketStatusTests
{
    [Fact]
    public void Stable_ids_and_descriptors_cover_the_enum()
    {
        Assert.Equal(1, (int)TicketStatus.Open);
        Assert.Equal(2, (int)TicketStatus.InProgress);
        Assert.Equal(3, (int)TicketStatus.Resolved);
        Assert.Equal(Enum.GetValues<TicketStatus>(), DescriptorData.TicketStatuses.Select(item => item.Id));
        Assert.Equal(3, DescriptorData.TicketStatuses.Select(item => item.Code).Distinct().Count());
        Assert.All(DescriptorData.TicketStatuses, item => Assert.Equal(item.Id, TicketStatuses.Parse(item.Code)));
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(999, null)]
    [InlineData(null, "resolved")]
    [InlineData(null, "Closed")]
    [InlineData(3, "Open")]
    [InlineData(3, "unknown")]
    [InlineData(null, null)]
    public void Unknown_or_conflicting_inputs_are_not_statuses(int? id, string? code) =>
        Assert.Null(TicketStatuses.FromRequest(id, code));

    [Fact]
    public void Legacy_and_numeric_inputs_share_a_single_mapping()
    {
        Assert.Equal(TicketStatus.Resolved, TicketStatuses.FromRequest(3, null));
        Assert.Equal(TicketStatus.Resolved, TicketStatuses.FromRequest(null, "Resolved"));
        Assert.Equal(TicketStatus.Resolved, TicketStatuses.FromRequest(3, "Resolved"));
    }
}
