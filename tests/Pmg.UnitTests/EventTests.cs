using Pmg.Application;
using Pmg.Domain;
using Xunit;

namespace Pmg.UnitTests;

public sealed class EventTests
{
    private static readonly EventInput Input = new("A", "B", "C", Guid.NewGuid(), "Hall",
        "2027-03-28T02:30:00+02:00", "2027-03-28T04:30:00+03:00");

    [Theory]
    [InlineData("2027-03-28T02:30:00")]
    [InlineData("2027-02-29T04:00:00Z")]
    [InlineData("2027-03-28")]
    [InlineData("2027-03-28T02:30:00+15:00")]
    public void InvalidInstants(string value) =>
        Assert.Equal(400, Assert.Throws<EventError>(() => EventRules.Instant(value)).Status);

    [Fact]
    public void SofiaClocksAndOrdering()
    {
        var content = Input.Content();
        Assert.Equal(DateTimeKind.Utc, content.Start.Kind);
        Assert.Equal(TimeSpan.FromHours(1), content.End - content.Start);
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Sofia");
        Assert.Equal(2, TimeZoneInfo.ConvertTimeFromUtc(content.Start, zone).Hour);
        Assert.Equal(4, TimeZoneInfo.ConvertTimeFromUtc(content.End, zone).Hour);
        Assert.Throws<EventError>(() => (Input with { End = "2027-03-28T00:30:00Z" }).Content());
        var autumn = (Input with { Start = "2027-10-31T03:30+03:00", End = "2027-10-31T03:30+02:00" }).Content();
        Assert.Equal(TimeSpan.FromHours(1), autumn.End - autumn.Start);
    }

    [Fact]
    public void HalfOpenWindow()
    {
        var item = new SchoolEvent("writer", Input.Content());
        bool Match(string? from, string? to) =>
            new EventQuery { From = from, To = to }.Validate().Overlaps(false).Compile()(item);
        Assert.True(Match("2027-03-28T01:00Z", null));
        Assert.False(Match(null, Input.Start));
        Assert.False(Match(Input.End, null));
        Assert.True(Match("2027-01-01T00:00Z", "2028-01-02T00:00Z"));
        Assert.Throws<EventError>(() => Match(Input.End, Input.Start));
        Assert.Throws<EventError>(() => Match("2027-01-01T00:00Z", "2028-01-02T00:01Z"));
    }

    [Fact]
    public void TransitionsAndPermissions()
    {
        var editor = new EventActor("writer", false, false);
        var publisher = new EventActor("reviewer", true, false);
        Assert.True(editor.CanChange("writer", EventAction.Submit));
        Assert.False(editor.CanChange("writer", EventAction.Publish));
        Assert.False(publisher.CanChange("writer", EventAction.Edit));
        Assert.True(publisher.CanChange("writer", EventAction.Archive));
        var item = new SchoolEvent("writer", Input.Content());
        Assert.Throws<InvalidEventTransition>(() => item.Apply(EventAction.Publish, publisher.Id));
        item.Apply(EventAction.Submit, editor.Id);
        Assert.Throws<InvalidEventTransition>(() => item.Apply(EventAction.Return, publisher.Id));
        item.Apply(EventAction.Publish, publisher.Id);
        item.Apply(EventAction.Draft, editor.Id);
        item.Apply(EventAction.Archive, publisher.Id);
        Assert.Throws<InvalidEventTransition>(() => item.Apply(EventAction.Draft, editor.Id));
    }
}
