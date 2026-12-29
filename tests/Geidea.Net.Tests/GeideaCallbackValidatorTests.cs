using System.Text.Json;
using Geidea.Models;
using Geidea.Webhooks;
using NUnit.Framework;

namespace Geidea.Net.Tests
{
    [TestFixture]
    public class GeideaCallbackValidatorTests
    {
        private const string MerchantPublicKey = "11111111-2222-3333-4444-555555555555";
        private const string ApiPassword = "test-api-password";

        private static string ValidCallbackJson() => @"{
            ""orderId"": ""aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"",
            ""merchantReferenceId"": ""order-123"",
            ""amount"": 100.00,
            ""currency"": ""EGP"",
            ""status"": ""Success"",
            ""timestamp"": ""2026-01-15T10:30:00Z"",
            ""signature"": ""6U34L0Tu3n5GjB2WdUU2EFOVUL7s5Dx3U66Qyg/Cs7I="",
            ""responseCode"": ""000"",
            ""responseMessage"": ""Success"",
            ""detailedResponseCode"": ""000"",
            ""detailedResponseMessage"": ""The operation was successful"",
            ""merchantPublicKey"": ""11111111-2222-3333-4444-555555555555""
        }";

        [Test]
        public void IsValidCallback_AcceptsGenuineCallback()
        {
            Assert.That(GeideaCallbackValidator.IsValidCallback(
                MerchantPublicKey, ApiPassword, ValidCallbackJson()), Is.True);
        }

        [Test]
        public void IsValidCallback_RejectsTamperedAmount()
        {
            var tampered = ValidCallbackJson().Replace(@"""amount"": 100.00", @"""amount"": 1.00");
            Assert.That(GeideaCallbackValidator.IsValidCallback(
                MerchantPublicKey, ApiPassword, tampered), Is.False);
        }

        [Test]
        public void IsValidCallback_RejectsWrongPassword()
        {
            Assert.That(GeideaCallbackValidator.IsValidCallback(
                MerchantPublicKey, "wrong-password", ValidCallbackJson()), Is.False);
        }

        [Test]
        public void IsValidCallback_RejectsMalformedJson()
        {
            Assert.That(GeideaCallbackValidator.IsValidCallback(
                MerchantPublicKey, ApiPassword, "{not json"), Is.False);
        }

        [Test]
        public void IsValidCallback_RejectsMissingSignature()
        {
            var noSig = ValidCallbackJson().Replace(
                @"""signature"": ""6U34L0Tu3n5GjB2WdUU2EFOVUL7s5Dx3U66Qyg/Cs7I="",", "");
            Assert.That(GeideaCallbackValidator.IsValidCallback(
                MerchantPublicKey, ApiPassword, noSig), Is.False);
        }

        [Test]
        public void IsValidCallback_RejectsNullInputs()
        {
            Assert.That(GeideaCallbackValidator.IsValidCallback(null, ApiPassword, ValidCallbackJson()), Is.False);
            Assert.That(GeideaCallbackValidator.IsValidCallback(MerchantPublicKey, null, ValidCallbackJson()), Is.False);
            Assert.That(GeideaCallbackValidator.IsValidCallback(MerchantPublicKey, ApiPassword, (string)null), Is.False);
            Assert.That(GeideaCallbackValidator.IsValidCallback(
                MerchantPublicKey, ApiPassword, (GeideaCallback)null), Is.False);
        }

        [Test]
        public void IsValidCallback_WorksWithDeserializedObject()
        {
            var callback = JsonSerializer.Deserialize<GeideaCallback>(ValidCallbackJson());
            Assert.That(callback, Is.Not.Null);
            Assert.That(callback.IsSuccess, Is.True);
            Assert.That(callback.OrderId, Is.EqualTo("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"));

            Assert.That(GeideaCallbackValidator.IsValidCallback(
                MerchantPublicKey, ApiPassword, callback), Is.True);
        }
    }
}
