using Calcusystem.Api.Http;
using FluentAssertions;
using MoNet;

namespace Calcusystem.Api.Test;

/* The one place the domain's failures become HTTP. */
public class FailureTranslationTests
{
    /* The guard that matters: a category added to the enum and forgotten here would otherwise be served as a 500
       with no sign anything was missed. */
    [Fact]
    public void EveryFailureCategoryHasAStatusCode()
    {
        var translating = () =>
        {
            foreach (var category in Enum.GetValues<FailureCategory>()) FailureTranslation.StatusFor(category);
        };

        translating.Should().NotThrow();
    }

    [Fact]
    public void NoFailureCategoryIsServedAsSuccess()
    {
        Enum.GetValues<FailureCategory>().Select(FailureTranslation.StatusFor)
            .Should().OnlyContain(status => status >= 400);
    }

    /* A draft that cannot be built is not a malformed request, and the two have to be told apart by status: a
       client retries one and fixes the other. */
    [Fact]
    public void AnUnbuildableDraftAndAnUnreadablePayloadDoNotShareAStatus()
    {
        FailureTranslation.StatusFor(FailureCategory.Unprocessable)
            .Should().NotBe(FailureTranslation.StatusFor(FailureCategory.Invalid));
    }
}
