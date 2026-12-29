using Geidea.Signature;
using NUnit.Framework;

namespace Geidea.Net.Tests
{
    [TestFixture]
    public class GeideaSignatureTests
    {
        private const string MerchantPublicKey = "11111111-2222-3333-4444-555555555555";
        private const string ApiPassword = "test-api-password";
        private const string Timestamp = "2026-01-15T10:30:00Z";
        private const string OrderId = "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee";

        [Test]
        public void GenerateSessionSignature_MatchesDocumentedAlgorithm()
        {
            // Vector computed with the algorithm from Geidea's docs:
            // Base64(HMAC-SHA256(apiPassword, merchantPublicKey + amount(F2) + currency + merchantReferenceId + timestamp))
            var signature = GeideaSignature.GenerateSessionSignature(
                MerchantPublicKey, 100.00m, "EGP", "order-123", Timestamp, ApiPassword);

            Assert.That(signature, Is.EqualTo("IwS1c/UyoYhziCrcEQUVRQJwgfdpS8RPiCDvUZ6kvPw="));
        }

        [Test]
        public void GenerateSessionSignature_FormatsAmountWithTwoDecimals()
        {
            // 100 and 100.00 must produce the same signature — amounts are always F2.
            var a = GeideaSignature.GenerateSessionSignature(MerchantPublicKey, 100m, "EGP", "r", Timestamp, ApiPassword);
            var b = GeideaSignature.GenerateSessionSignature(MerchantPublicKey, 100.00m, "EGP", "r", Timestamp, ApiPassword);
            Assert.That(b, Is.EqualTo(a));
        }

        [Test]
        public void GenerateRefundSignature_MatchesDocumentedAlgorithm()
        {
            // Base64(HMAC-SHA256(apiPassword, timestamp + merchantPublicKey + refundAmount(F2) + orderId))
            var signature = GeideaSignature.GenerateRefundSignature(
                Timestamp, MerchantPublicKey, 50.50m, OrderId, ApiPassword);

            Assert.That(signature, Is.EqualTo("JdBm45UPf/TMyWmiujaC5tUFXV75xYVD5aC+JvMdZxc="));
        }

        [Test]
        public void GenerateCallbackSignature_MatchesDocumentedAlgorithm()
        {
            // Base64(HMAC-SHA256(apiPassword, merchantPublicKey + amount(F2) + currency + orderId + status + merchantReferenceId + timestamp))
            var signature = GeideaSignature.GenerateCallbackSignature(
                MerchantPublicKey, 100.00m, "EGP", OrderId, "Success", "order-123", Timestamp, ApiPassword);

            Assert.That(signature, Is.EqualTo("6U34L0Tu3n5GjB2WdUU2EFOVUL7s5Dx3U66Qyg/Cs7I="));
        }

        [Test]
        public void Signatures_DifferPerOperation()
        {
            // Operation-specific field lists must not be interchangeable.
            var session = GeideaSignature.GenerateSessionSignature(MerchantPublicKey, 100m, "EGP", "r", Timestamp, ApiPassword);
            var refund = GeideaSignature.GenerateRefundSignature(Timestamp, MerchantPublicKey, 100m, OrderId, ApiPassword);
            var callback = GeideaSignature.GenerateCallbackSignature(MerchantPublicKey, 100m, "EGP", OrderId, "Success", "r", Timestamp, ApiPassword);

            Assert.That(refund, Is.Not.EqualTo(session));
            Assert.That(callback, Is.Not.EqualTo(session));
            Assert.That(callback, Is.Not.EqualTo(refund));
        }

        [Test]
        public void FormatAmount_AlwaysTwoDecimalsInvariant()
        {
            Assert.That(GeideaSignature.FormatAmount(100m), Is.EqualTo("100.00"));
            Assert.That(GeideaSignature.FormatAmount(100.5m), Is.EqualTo("100.50"));
            Assert.That(GeideaSignature.FormatAmount(0.01m), Is.EqualTo("0.01"));
        }

        [Test]
        public void GenerateTimestamp_ReturnsNonEmptyValue()
        {
            var ts = GeideaSignature.GenerateTimestamp();
            Assert.That(ts, Is.Not.Null);
            Assert.That(ts, Is.Not.Empty);
        }
    }
}
