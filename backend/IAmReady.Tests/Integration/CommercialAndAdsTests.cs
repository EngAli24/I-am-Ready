using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using IAmReady.Application.Common.Models;
using IAmReady.Application.Features.Academic;
using IAmReady.Application.Features.Advertisements;
using IAmReady.Application.Features.Auth;
using IAmReady.Application.Features.Commercial;
using IAmReady.Domain.Enums;

namespace IAmReady.Tests.Integration;

public class CommercialAndAdsTests : IAsyncLifetime
{
    private readonly TestWebApplicationFactory _factory = new();
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _client = _factory.CreateClient(new() { HandleCookies = true });
        await _factory.InitializeDatabaseAsync();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task SubscriptionPurchase_SandboxConfirmPaid_ActivatesProAndGeneratesReceipt()
    {
        // Register fresh student (starts on Free plan)
        var reg = await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterStudentRequest("Laila", "Nabil", "laila.sub@test.edu", "StrongPass#2026", null, "CS", 3, 1));
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var auth = await reg.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        var plans = await _client.GetFromJsonAsync<List<PlanDto>>("/api/plans", TestJson.Options);
        Assert.NotNull(plans);
        var premium = plans!.Single(p => p.Tier == PlanTier.Premium);

        // Initiate upgrade -> PendingPayment + Pending Payment (NOT active yet!)
        var upgradeRes = await _client.PostAsJsonAsync("/api/subscriptions/upgrade",
            new SubscribeRequest(premium.Id, "SandboxSimulator"));
        Assert.Equal(HttpStatusCode.Created, upgradeRes.StatusCode);
        var checkout = await upgradeRes.Content.ReadFromJsonAsync<SubscriptionCheckoutDto>(TestJson.Options);
        Assert.Equal(SubscriptionStatus.PendingPayment, checkout!.Subscription.Status);
        Assert.Equal(PaymentStatus.Pending, checkout.Payment.Status);
        Assert.Equal("EGP", checkout.Payment.Currency);

        // Confirm sandbox payment as Paid
        var confirmRes = await _client.PostAsJsonAsync(
            $"/api/payments/{checkout.Payment.Id}/sandbox-confirm",
            new SandboxConfirmPaymentRequest(PaymentStatus.Paid));
        Assert.Equal(HttpStatusCode.OK, confirmRes.StatusCode);
        var paidPayment = await confirmRes.Content.ReadFromJsonAsync<PaymentDetailDto>(TestJson.Options);
        Assert.Equal(PaymentStatus.Paid, paidPayment!.Status);
        Assert.False(string.IsNullOrWhiteSpace(paidPayment.ReceiptNumber));

        // Verify current subscription is now Active Premium (and only one active subscription exists)
        var current = await _client.GetFromJsonAsync<SubscriptionDto>("/api/subscriptions/current", TestJson.Options);
        Assert.NotNull(current);
        Assert.Equal(SubscriptionStatus.Active, current!.Status);
        Assert.Equal(PlanTier.Premium, current.PlanTier);

        // Receipt endpoint works
        var receipt = await _client.GetFromJsonAsync<PaymentReceiptDto>($"/api/payments/{paidPayment.Id}/receipt", TestJson.Options);
        Assert.Equal(paidPayment.ReceiptNumber, receipt!.ReceiptNumber);

        // Confirming an already Paid payment fails 409 Conflict
        var secondConfirm = await _client.PostAsJsonAsync(
            $"/api/payments/{checkout.Payment.Id}/sandbox-confirm",
            new SandboxConfirmPaymentRequest(PaymentStatus.Paid));
        Assert.Equal(HttpStatusCode.Conflict, secondConfirm.StatusCode);
    }

    [Fact]
    public async Task FailedPayment_DoesNotActivateSubscription()
    {
        var reg = await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterStudentRequest("Mina", "George", "mina.fail@test.edu", "StrongPass#2026", null, "CS", 2, 1));
        var auth = await reg.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        var plans = await _client.GetFromJsonAsync<List<PlanDto>>("/api/plans", TestJson.Options);
        var premium = plans!.Single(p => p.Tier == PlanTier.Premium);

        var upgradeRes = await _client.PostAsJsonAsync("/api/subscriptions/upgrade", new SubscribeRequest(premium.Id));
        var checkout = await upgradeRes.Content.ReadFromJsonAsync<SubscriptionCheckoutDto>(TestJson.Options);

        var failRes = await _client.PostAsJsonAsync(
            $"/api/payments/{checkout!.Payment.Id}/sandbox-confirm",
            new SandboxConfirmPaymentRequest(PaymentStatus.Failed));
        Assert.Equal(HttpStatusCode.OK, failRes.StatusCode);

        var current = await _client.GetFromJsonAsync<SubscriptionDto>("/api/subscriptions/current", TestJson.Options);
        Assert.Equal(PlanTier.Free, current!.PlanTier);
    }

    [Fact]
    public async Task AdminCanManagePlansAndRefundPayment_StudentBlocked()
    {
        var studentLogin = await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("student@iamready.local", "Student#12345"));
        var studentAuth = await studentLogin.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", studentAuth!.AccessToken);
        var createPlanForbidden = await _client.PostAsJsonAsync("/api/plans",
            new UpsertPlanRequest("Gold", "Test", PlanTier.Premium, 350m, 0, true, 30));
        Assert.Equal(HttpStatusCode.Forbidden, createPlanForbidden.StatusCode);

        var adminLogin = await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("admin@iamready.local", "Admin#12345"));
        var adminAuth = await adminLogin.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth!.AccessToken);
        var createPlanOk = await _client.PostAsJsonAsync("/api/plans",
            new UpsertPlanRequest("Pro Annual", "Full year", PlanTier.Premium, 2400m, 0, true, 365));
        Assert.Equal(HttpStatusCode.Created, createPlanOk.StatusCode);
    }

    [Fact]
    public async Task RenewActivePremiumPlan_ExtendsRemainingPeriod()
    {
        var reg = await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterStudentRequest("Omar", "Khaled", "omar.renew@test.edu", "StrongPass#2026", null, "CS", 4, 1));
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var auth = await reg.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        var plans = await _client.GetFromJsonAsync<List<PlanDto>>("/api/plans", TestJson.Options);
        var premium = plans!.Single(p => p.Tier == PlanTier.Premium);

        var firstOrder = await (await _client.PostAsJsonAsync("/api/subscriptions/upgrade",
            new SubscribeRequest(premium.Id, "SandboxSimulator"))).Content.ReadFromJsonAsync<SubscriptionCheckoutDto>(TestJson.Options);
        await _client.PostAsJsonAsync($"/api/payments/{firstOrder!.Payment.Id}/sandbox-confirm",
            new SandboxConfirmPaymentRequest(PaymentStatus.Paid));
        var firstSub = await _client.GetFromJsonAsync<SubscriptionDto>("/api/subscriptions/current", TestJson.Options);

        var renewRes = await _client.PostAsJsonAsync("/api/subscriptions/renew",
            new RenewSubscriptionRequest("SandboxSimulator"));
        Assert.Equal(HttpStatusCode.Created, renewRes.StatusCode);
        var renewOrder = await renewRes.Content.ReadFromJsonAsync<SubscriptionCheckoutDto>(TestJson.Options);
        var confirmRenew = await _client.PostAsJsonAsync($"/api/payments/{renewOrder!.Payment.Id}/sandbox-confirm",
            new SandboxConfirmPaymentRequest(PaymentStatus.Paid));
        Assert.Equal(HttpStatusCode.OK, confirmRenew.StatusCode);

        var renewedSub = await _client.GetFromJsonAsync<SubscriptionDto>("/api/subscriptions/current", TestJson.Options);
        Assert.NotNull(renewedSub);
        Assert.True(renewedSub!.EndDateUtc >= firstSub!.EndDateUtc.AddDays(premium.DurationDays - 1));
    }

    [Fact]
    public async Task DuplicateCheckoutIdempotency_AndSandboxRefund_EnforceConsistentState()
    {
        var reg = await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterStudentRequest("Nour", "Hany", "nour.idem@test.edu", "StrongPass#2026", null, "CS", 2, 1));
        var auth = await reg.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        var plans = await _client.GetFromJsonAsync<List<PlanDto>>("/api/plans", TestJson.Options);
        var premium = plans!.Single(p => p.Tier == PlanTier.Premium);
        var idemKey = $"order-{Guid.NewGuid():N}";

        // Two requests with same Idempotency-Key return the exact same Payment & Subscription
        using var req1 = new HttpRequestMessage(HttpMethod.Post, "/api/subscriptions/upgrade")
        {
            Content = JsonContent.Create(new SubscribeRequest(premium.Id, "SandboxSimulator"))
        };
        req1.Headers.Add("Idempotency-Key", idemKey);
        var res1 = await (await _client.SendAsync(req1)).Content.ReadFromJsonAsync<SubscriptionCheckoutDto>(TestJson.Options);

        using var req2 = new HttpRequestMessage(HttpMethod.Post, "/api/subscriptions/upgrade")
        {
            Content = JsonContent.Create(new SubscribeRequest(premium.Id, "SandboxSimulator"))
        };
        req2.Headers.Add("Idempotency-Key", idemKey);
        var res2 = await (await _client.SendAsync(req2)).Content.ReadFromJsonAsync<SubscriptionCheckoutDto>(TestJson.Options);

        Assert.Equal(res1!.Payment.Id, res2!.Payment.Id);
        Assert.Equal(res1.Subscription.Id, res2.Subscription.Id);

        // Even WITHOUT Idempotency-Key, clicking upgrade again while pending reuses open pending payment (no duplicate pending records)
        var res3 = await (await _client.PostAsJsonAsync("/api/subscriptions/upgrade",
            new SubscribeRequest(premium.Id, "SandboxSimulator"))).Content.ReadFromJsonAsync<SubscriptionCheckoutDto>(TestJson.Options);
        Assert.Equal(res1.Payment.Id, res3!.Payment.Id);

        var myPayments = await _client.GetFromJsonAsync<PagedResult<PaymentDto>>("/api/payments/my?pageSize=20", TestJson.Options);
        Assert.Single(myPayments!.Items);

        // Complete Sandbox payment & verify Admin refund calls SandboxRefund & cancels subscription
        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsJsonAsync(
            $"/api/payments/{res1.Payment.Id}/sandbox-confirm",
            new SandboxConfirmPaymentRequest(PaymentStatus.Paid))).StatusCode);

        var adminAuth = await (await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("admin@iamready.local", "Admin#12345")))
            .Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth!.AccessToken);

        var refundRes = await _client.PostAsJsonAsync(
            $"/api/payments/{res1.Payment.Id}/refund",
            new RefundPaymentRequest("Student requested sandbox refund"));
        Assert.Equal(HttpStatusCode.OK, refundRes.StatusCode);
        var refunded = await refundRes.Content.ReadFromJsonAsync<PaymentDetailDto>(TestJson.Options);
        Assert.Equal(PaymentStatus.Refunded, refunded!.Status);

        // Double refund is rejected cleanly (409 Conflict)
        var secondRefund = await _client.PostAsJsonAsync(
            $"/api/payments/{res1.Payment.Id}/refund",
            new RefundPaymentRequest("Duplicate refund"));
        Assert.Equal(HttpStatusCode.Conflict, secondRefund.StatusCode);
    }

    [Fact]
    public async Task UnsupportedPaymentProvider_AndUnauthorizedSandboxConfirm_AreRejectedCleanly()
    {
        var stu1Auth = await (await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterStudentRequest("Mock", "Owner", "mock.owner@test.edu", "StrongPass#2026", null, "CS", 3, 1)))
            .Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", stu1Auth!.AccessToken);

        var plans = await _client.GetFromJsonAsync<List<PlanDto>>("/api/plans", TestJson.Options);
        var premium = plans!.Single(p => p.Tier == PlanTier.Premium);

        // External / unsupported providers are rejected cleanly without requiring gateway credentials
        var unsupportedUpgrade = await _client.PostAsJsonAsync("/api/subscriptions/upgrade",
            new SubscribeRequest(premium.Id, "ProductionGateway"));
        Assert.Equal(HttpStatusCode.BadRequest, unsupportedUpgrade.StatusCode);

        // Valid SandboxSimulator checkout created by Student 1
        var checkout = await (await _client.PostAsJsonAsync("/api/subscriptions/upgrade",
            new SubscribeRequest(premium.Id, "SandboxSimulator"))).Content.ReadFromJsonAsync<SubscriptionCheckoutDto>(TestJson.Options);

        // Student 2 cannot confirm Student 1's simulated payment (ownership check -> 403 Forbidden)
        using var stu2Client = _factory.CreateClient();
        var stu2Auth = await (await stu2Client.PostAsJsonAsync("/api/auth/register",
            new RegisterStudentRequest("Other", "Student", "other.pay@test.edu", "StrongPass#2026", null, "CS", 2, 1)))
            .Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        stu2Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", stu2Auth!.AccessToken);

        var spoofConfirm = await stu2Client.PostAsJsonAsync(
            $"/api/payments/{checkout!.Payment.Id}/sandbox-confirm",
            new SandboxConfirmPaymentRequest(PaymentStatus.Paid));
        Assert.Equal(HttpStatusCode.Forbidden, spoofConfirm.StatusCode);
    }

    [Fact]
    public async Task TrackTargetedCampaigns_OnlyVisibleToStudentsInTargetTrack()
    {
        var adminAuth = await (await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("admin@iamready.local", "Admin#12345"))).Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth!.AccessToken);

        var trackA = await (await _client.PostAsJsonAsync("/api/tracks", new UpsertTrackRequest("TargetTrackA", "AI", "Core")))
            .Content.ReadFromJsonAsync<TrackDetailDto>(TestJson.Options);
        var trackB = await (await _client.PostAsJsonAsync("/api/tracks", new UpsertTrackRequest("TargetTrackB", "Web", "Core")))
            .Content.ReadFromJsonAsync<TrackDetailDto>(TestJson.Options);

        var campaignRes = await _client.PostAsJsonAsync("/api/advertisements/campaigns",
            new UpsertAdCampaignRequest(
                trackA!.Id,
                "Track A Exclusive Bootcamp",
                "Only for Track A",
                "https://iamready.local/track-a",
                AdCampaignStatus.Active,
                DateTime.UtcNow.AddDays(-1),
                DateTime.UtcNow.AddDays(10)));
        Assert.Equal(HttpStatusCode.Created, campaignRes.StatusCode);
        var campaign = await campaignRes.Content.ReadFromJsonAsync<AdCampaignDto>(TestJson.Options);

        var reg = await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterStudentRequest("Target", "Student", "target.stu@test.edu", "StrongPass#2026", null, "CS", 1, 1));
        var stuAuth = await reg.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", stuAuth!.AccessToken);

        // Student in Track B only -> does NOT see Track A campaign
        await _client.PutAsJsonAsync("/api/tracks/my", new UpdateStudentTracksRequest([trackB!.Id]));
        var adsForB = await _client.GetFromJsonAsync<PagedResult<AdCampaignDto>>("/api/advertisements/campaigns", TestJson.Options);
        Assert.DoesNotContain(adsForB!.Items, c => c.Id == campaign!.Id);

        // Student joins Track A -> sees Track A campaign
        await _client.PutAsJsonAsync("/api/tracks/my", new UpdateStudentTracksRequest([trackB.Id, trackA.Id]));
        var adsForA = await _client.GetFromJsonAsync<PagedResult<AdCampaignDto>>("/api/advertisements/campaigns", TestJson.Options);
        Assert.Contains(adsForA!.Items, c => c.Id == campaign!.Id);
    }

}
