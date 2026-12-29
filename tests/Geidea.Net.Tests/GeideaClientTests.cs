using System;
using System.Net.Http;
using System.Threading.Tasks;
using Geidea.Models;
using NUnit.Framework;

namespace Geidea.Net.Tests
{
    [TestFixture]
    public class GeideaClientTests
    {
        private static GeideaClientOptions Options() => new GeideaClientOptions
        {
            MerchantPublicKey = "11111111-2222-3333-4444-555555555555",
            ApiPassword = "test-api-password",
            Environment = GeideaEnvironment.Egypt
        };

        private static CreateSessionRequest SessionRequest() => new CreateSessionRequest
        {
            Amount = 250.00m,
            Currency = "EGP",
            MerchantReferenceId = "order-1001",
            CallbackUrl = "https://myshop.com/api/payments/geidea/callback",
            ReturnUrl = "https://myshop.com/checkout/done",
            Language = "ar",
            Timestamp = "2026-01-15T10:30:00Z"
        };

        private const string SessionJson = @"{
            ""session"": {
                ""id"": ""0b02b503-fbf8-49dd-cdec-08dcdb056790"",
                ""amount"": 250.00,
                ""currency"": ""EGP"",
                ""callbackUrl"": ""https://myshop.com/api/payments/geidea/callback"",
                ""returnUrl"": ""https://myshop.com/checkout/done"",
                ""expiryDate"": ""2026-01-15T10:45:00Z"",
                ""status"": ""Initiated"",
                ""merchantId"": ""e80ece7e-fb2a-4c0b-de94-08d8a29a107b"",
                ""merchantPublicKey"": ""11111111-2222-3333-4444-555555555555"",
                ""language"": ""ar"",
                ""merchantReferenceId"": ""order-1001"",
                ""paymentOperation"": ""Pay"",
                ""cardOnFile"": false
            },
            ""responseMessage"": ""Success"",
            ""detailedResponseMessage"": ""The operation was successful"",
            ""language"": ""EN"",
            ""responseCode"": ""000"",
            ""detailedResponseCode"": ""000""
        }";

        [Test]
        public async Task CreateSessionAsync_PostsToSessionEndpointWithBasicAuth()
        {
            var handler = new SequencedHandler(new[] { SessionJson });
            var client = new GeideaClient(Options(), new HttpClient(handler));

            var result = await client.CreateSessionAsync(SessionRequest());

            Assert.That(result.Session.Id, Is.EqualTo("0b02b503-fbf8-49dd-cdec-08dcdb056790"));
            Assert.That(result.Session.Status, Is.EqualTo("Initiated"));
            Assert.That(result.IsSuccess, Is.True);

            Assert.That(handler.Requests.Count, Is.EqualTo(1));
            var req = handler.Requests[0];
            Assert.That(req.Method, Is.EqualTo("POST"));
            Assert.That(req.Url.EndsWith("/payment-intent/api/v2/direct/session"), Is.True);

            // Basic auth: base64("merchantPublicKey:apiPassword")
            Assert.That(req.Authorization.StartsWith("Basic "), Is.True);
            var decoded = System.Text.Encoding.UTF8.GetString(
                System.Convert.FromBase64String(req.Authorization.Substring("Basic ".Length)));
            Assert.That(decoded, Is.EqualTo("11111111-2222-3333-4444-555555555555:test-api-password"));
        }

        [Test]
        public async Task CreateSessionAsync_IncludesHmacSignatureInBody()
        {
            var handler = new SequencedHandler(new[] { SessionJson });
            var client = new GeideaClient(Options(), new HttpClient(handler));

            await client.CreateSessionAsync(SessionRequest());

            var body = handler.Requests[0].Body;
            Assert.That(body.Contains("\"signature\""), Is.True);
            // The signature must NOT be empty.
            Assert.That(body.Contains("\"signature\":null"), Is.False);
            Assert.That(body.Contains("\"signature\":\"\""), Is.False);
        }

        [Test]
        public async Task CreateSessionAsync_AutoGeneratesTimestampWhenMissing()
        {
            var handler = new SequencedHandler(new[] { SessionJson });
            var client = new GeideaClient(Options(), new HttpClient(handler));

            var request = SessionRequest();
            request.Timestamp = null;

            await client.CreateSessionAsync(request);

            Assert.That(request.Timestamp, Is.Not.Null);
            Assert.That(request.Signature, Is.Not.Empty);
            Assert.That(handler.Requests[0].Body.Contains(request.Timestamp), Is.True);
        }

        [Test]
        public void CreateSessionAsync_ThrowsGeideaApiExceptionOnGatewayError()
        {
            var handler = new SequencedHandler(new[]
            {
                @"{ ""responseMessage"": ""Failed"", ""detailedResponseMessage"": ""Invalid signature"",
                    ""responseCode"": ""101"", ""detailedResponseCode"": ""101"" }"
            });
            var client = new GeideaClient(Options(), new HttpClient(handler));

            var ex = Assert.ThrowsAsync<GeideaApiException>((Func<Task>)(async () =>
                await client.CreateSessionAsync(SessionRequest())));

            Assert.That(ex.ResponseCode, Is.EqualTo("101"));
            Assert.That(ex.DetailedResponseMessage, Is.EqualTo("Invalid signature"));
        }

        [Test]
        public void CreateSessionAsync_ValidatesRequiredFields()
        {
            var client = new GeideaClient(Options(), new HttpClient(new SequencedHandler(new string[0])));

            Assert.ThrowsAsync<System.ArgumentException>((Func<Task>)(() =>
                client.CreateSessionAsync(new CreateSessionRequest { Amount = 0, Currency = "EGP", CallbackUrl = "https://x.com" })));
            Assert.ThrowsAsync<System.ArgumentException>((Func<Task>)(() =>
                client.CreateSessionAsync(new CreateSessionRequest { Amount = 10, Currency = "", CallbackUrl = "https://x.com" })));
            Assert.ThrowsAsync<System.ArgumentException>((Func<Task>)(() =>
                client.CreateSessionAsync(new CreateSessionRequest { Amount = 10, Currency = "EGP", CallbackUrl = "" })));
        }

        [Test]
        public async Task GetOrderAsync_CallsFetchOrderEndpoint()
        {
            var orderId = "47bbd481-fdc0-44e2-5dda-08db15bcae4b";
            var handler = new SequencedHandler(new[]
            {
                @"{ ""order"": { ""orderId"": """ + orderId + @""", ""amount"": 123.21, ""currency"": ""SAR"",
                    ""detailedStatus"": ""Paid"", ""status"": ""Success"", ""transactions"": [] },
                   ""responseCode"": ""000"", ""responseMessage"": ""Success"" }"
            });
            var client = new GeideaClient(Options(), new HttpClient(handler));

            var result = await client.GetOrderAsync(orderId);

            Assert.That(result.Order.OrderId, Is.EqualTo(orderId));
            Assert.That(result.Order.DetailedStatus, Is.EqualTo("Paid"));
            Assert.That(result.Order.Amount, Is.EqualTo(123.21m));

            Assert.That(handler.Requests.Count, Is.EqualTo(1));
            Assert.That(handler.Requests[0].Method, Is.EqualTo("GET"));
            Assert.That(handler.Requests[0].Url.EndsWith("/pgw/api/v1/direct/order/" + orderId), Is.True);
        }

        [Test]
        public async Task RefundAsync_PostsToRefundEndpointWithSignature()
        {
            var orderId = "47bbd481-fdc0-44e2-5dda-08db15bcae4b";
            var handler = new SequencedHandler(new[]
            {
                @"{ ""order"": { ""orderId"": """ + orderId + @""", ""amount"": 123.21, ""currency"": ""SAR"",
                    ""detailedStatus"": ""PartiallyRefunded"", ""status"": ""Success"" },
                   ""responseCode"": ""000"", ""responseMessage"": ""Success"" }"
            });
            var client = new GeideaClient(Options(), new HttpClient(handler));

            var result = await client.RefundAsync(new RefundRequest
            {
                OrderId = orderId,
                RefundAmount = 50.00m,
                Timestamp = "2026-01-15T10:30:00Z"
            });

            Assert.That(result.Order.DetailedStatus, Is.EqualTo("PartiallyRefunded"));

            var req = handler.Requests[0];
            Assert.That(req.Url.EndsWith("/pgw/api/v2/direct/refund"), Is.True);
            Assert.That(req.Body.Contains("\"signature\""), Is.True);
            Assert.That(req.Body.Contains("\"signature\":null"), Is.False);
        }

        [Test]
        public async Task CancelOrderAsync_Accepts010AsSuccess()
        {
            var orderId = "ddaf3eb8-645e-43d3-99ef-08db103ef12c";
            var handler = new SequencedHandler(new[]
            {
                @"{ ""orderId"": """ + orderId + @""", ""responseMessage"": ""Cancelled"",
                    ""detailedResponseMessage"": ""Order cancelled by user"",
                    ""language"": ""en"",
                    ""responseCode"": ""010"", ""detailedResponseCode"": ""001"" }"
            });
            var client = new GeideaClient(Options(), new HttpClient(handler));

            // Geidea reports a successful cancellation with responseCode "010" — must not throw.
            var result = await client.CancelOrderAsync(orderId, "CancelledByUser");

            Assert.That(result.OrderId, Is.EqualTo(orderId));
            Assert.That(result.ResponseCode, Is.EqualTo("010"));

            var req = handler.Requests[0];
            Assert.That(req.Method, Is.EqualTo("POST"));
            Assert.That(req.Url.EndsWith("/pgw/api/v1/direct/cancel"), Is.True);
            Assert.That(req.Body.Contains(orderId), Is.True);
        }

        [Test]
        public void GetCheckoutUrl_BuildsEnvironmentSpecificUrl()
        {
            var sessionId = "0b02b503-fbf8-49dd-cdec-08dcdb056790";

            var egypt = new GeideaClient(Options(), new HttpClient(new SequencedHandler(new string[0])));
            Assert.That(egypt.GetCheckoutUrl(sessionId), Is.EqualTo("https://www.merchant.geidea.net/hpp/checkout/?" + sessionId));

            var saudiOptions = Options();
            saudiOptions.Environment = GeideaEnvironment.Saudi;
            var saudi = new GeideaClient(saudiOptions, new HttpClient(new SequencedHandler(new string[0])));
            Assert.That(saudi.GetCheckoutUrl(sessionId), Is.EqualTo("https://www.ksamerchant.geidea.net/hpp/checkout/?" + sessionId));

            var uaeOptions = Options();
            uaeOptions.Environment = GeideaEnvironment.UAE;
            var uae = new GeideaClient(uaeOptions, new HttpClient(new SequencedHandler(new string[0])));
            Assert.That(uae.GetCheckoutUrl(sessionId), Is.EqualTo("https://payments.geidea.ae/hpp/checkout/?" + sessionId));
        }

        [Test]
        public void BaseUrl_ResolvesPerEnvironment()
        {
            Assert.That(Options().BaseUrl, Is.EqualTo("https://api.merchant.geidea.net"));

            var saudi = Options();
            saudi.Environment = GeideaEnvironment.Saudi;
            Assert.That(saudi.BaseUrl, Is.EqualTo("https://api.ksamerchant.geidea.net"));

            var uae = Options();
            uae.Environment = GeideaEnvironment.UAE;
            Assert.That(uae.BaseUrl, Is.EqualTo("https://api.geidea.ae"));
        }

        [Test]
        public void Constructor_RejectsMissingCredentials()
        {
            Assert.Throws<System.InvalidOperationException>((Action)(() =>
                new GeideaClient(new GeideaClientOptions { ApiPassword = "x" })));
            Assert.Throws<System.InvalidOperationException>((Action)(() =>
                new GeideaClient(new GeideaClientOptions { MerchantPublicKey = "x" })));
        }
    }
}
