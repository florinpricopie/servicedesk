using ServiceDesk.Application.Common.Results;
using Xunit;

namespace ServiceDesk.UnitTests.Common;

public sealed class ResultTests
{
    private enum LocalError { Rejected }

    [Fact]
    public void Success_has_a_non_null_value_and_no_error()
    {
        var result = Result<string, LocalError>.Success("accepted");
        Assert.Null(result.Error);
        Assert.Equal("accepted", result.Value);
        Assert.Throws<ArgumentNullException>(() => Result<string, LocalError>.Success(null!));
    }

    [Fact]
    public void Even_a_zero_valued_error_cannot_be_read_as_success()
    {
        var result = Result<string, LocalError>.Failure(LocalError.Rejected);
        Assert.Equal(LocalError.Rejected, result.Error);
        Assert.Throws<InvalidOperationException>(() => result.Value);
    }
}
