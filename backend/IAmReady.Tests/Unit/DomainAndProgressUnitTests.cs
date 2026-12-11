using IAmReady.Application.Common.Options;
using IAmReady.Domain.Common;
using IAmReady.Domain.Entities.Assessment;
using IAmReady.Domain.Entities.Commercial;
using IAmReady.Domain.Entities.Content;
using IAmReady.Domain.Entities.Practical;
using IAmReady.Domain.Enums;
using IAmReady.Infrastructure.Services;
using Microsoft.Extensions.Options;

namespace IAmReady.Tests.Unit;

public class DomainAndProgressUnitTests
{
    [Fact]
    public void ConfigurableProgressStrategy_ComputesWeightedAndNormalizedProgress()
    {
        var strategy = new ConfigurableWeightedProgressStrategy(Options.Create(new ProgressTrackingOptions
        {
            MaterialsWeight = 0.40,
            QuizzesWeight = 0.30,
            ExercisesWeight = 0.30
        }));

        // Full course with all 3 activity types: (50%*0.4 + 100%*0.3 + 0%*0.3) = 50%
        var full = strategy.ComputeCourseProgress(Guid.NewGuid(), 2, 4, 1, 1, 0, 2);
        Assert.Equal(50.0m, full.OverallPercent);

        // Course with only materials & quizzes (no exercises -> weights normalized 0.4/0.7 and 0.3/0.7)
        var noEx = strategy.ComputeCourseProgress(Guid.NewGuid(), 4, 4, 0, 1, 0, 0);
        Assert.Equal(57.1m, noEx.OverallPercent);
        Assert.Equal(0, noEx.EffectiveExercisesWeight);

        // Negative weight validation
        var badStrategy = new ConfigurableWeightedProgressStrategy(Options.Create(new ProgressTrackingOptions
        {
            MaterialsWeight = -0.10,
            QuizzesWeight = 0.50,
            ExercisesWeight = 0.50
        }));
        Assert.Throws<DomainValidationException>(() => badStrategy.ComputeCourseProgress(Guid.NewGuid(), 1, 1, 1, 1, 1, 1));
    }

    [Fact]
    public void PaymentAndSubscriptionStateTransitions_BlockInvalidTransitions()
    {
        var payment = new Payment { Amount = 250m, Status = PaymentStatus.Pending };
        Assert.Throws<ConflictException>(() => payment.MarkRefunded());

        payment.MarkPaid("REF-1", "RCP-1", DateTime.UtcNow);
        Assert.Throws<ConflictException>(() => payment.MarkFailed());

        payment.MarkRefunded();
        Assert.Equal(PaymentStatus.Refunded, payment.Status);

        var sub = new Subscription
        {
            StartDateUtc = DateTime.UtcNow,
            EndDateUtc = DateTime.UtcNow.AddDays(30),
            Status = SubscriptionStatus.PendingPayment
        };
        sub.Activate();
        Assert.Throws<ConflictException>(() => sub.Activate());
    }

    [Fact]
    public void SubmissionAndQuestionRules_EnforceDomainInvariants()
    {
        var submission = new Submission { Status = SubmissionStatus.Submitted };
        submission.StartReview();
        submission.ApplyReviewResult(ReviewResultStatus.Accepted);
        Assert.Throws<ConflictException>(() => submission.StartReview());

        var mat = new Material { Status = MaterialStatus.Approved };
        Assert.Throws<ConflictException>(() => mat.Cancel());

        var q = new Question();
        q.Choices.Add(new Choice { Text = "A", IsCorrect = false });
        q.Choices.Add(new Choice { Text = "B", IsCorrect = false });
        q.Choices.Add(new Choice { Text = "C", IsCorrect = false });
        Assert.Throws<DomainValidationException>(() => q.ValidateChoices());
    }
}
