using Agenda.Domain.Common;
using Agenda.Domain.Scheduling;

namespace Agenda.UnitTests.Domain;

public class TimeRangeTests
{
    private static TimeRange Range(string start, string end) => new(TimeOnly.Parse(start), TimeOnly.Parse(end));

    [Theory]
    [InlineData("10:00", "10:00")]
    [InlineData("11:00", "10:00")]
    public void Constructor_RejectsStartNotBeforeEnd(string start, string end) =>
        Assert.Throws<DomainException>(() => Range(start, end));

    [Theory]
    [InlineData("09:10", "10:00")]
    [InlineData("09:00", "10:20")]
    public void Constructor_RejectsTimesOutsideTheGrid(string start, string end) =>
        Assert.Throws<DomainException>(() => Range(start, end));

    [Fact]
    public void Subtract_InTheMiddle_SplitsInTwo()
    {
        var result = Range("09:00", "12:00").Subtract(Range("10:00", "10:30")).ToList();

        Assert.Equal([Range("09:00", "10:00"), Range("10:30", "12:00")], result);
    }

    [Fact]
    public void Subtract_AtTheStart_KeepsTheRest()
    {
        var result = Range("09:00", "12:00").Subtract(Range("09:00", "10:00")).ToList();

        Assert.Equal([Range("10:00", "12:00")], result);
    }

    [Fact]
    public void Subtract_NoOverlap_KeepsTheWholeRange()
    {
        var result = Range("09:00", "10:00").Subtract(Range("10:00", "11:00")).ToList();

        Assert.Equal([Range("09:00", "10:00")], result);
    }

    [Fact]
    public void Subtract_CoveringEverything_LeavesNothing() =>
        Assert.Empty(Range("09:00", "10:00").Subtract(Range("08:00", "11:00")));
}
