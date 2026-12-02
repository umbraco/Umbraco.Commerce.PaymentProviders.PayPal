using System.Reflection;
using FluentAssertions;
using Flurl.Http.Testing;
using Umbraco.Commerce.Core.Models;
using Umbraco.Commerce.Core.PaymentProviders;

namespace Umbraco.Commerce.PaymentProviders.PayPal.UnitTests
{
    // Story PROV-NOOP AC1: resetting a started PayPal payment needs no call to PayPal, because Core drops the
    // old PayPal order's webhook once its reference no longer matches the order.
    public sealed class PayPalCloseOpenPaymentTests : IDisposable
    {
        private readonly HttpTest _http = new();

        public void Dispose()
        {
            _http.Dispose();
            GC.SuppressFinalize(this);
        }

        [Fact]
        public void Given_The_PayPal_Provider_Then_It_Declares_Its_Own_CloseOpenPaymentAsync()
        {
            MethodInfo? method = typeof(PayPalCheckoutOneTimePaymentProvider).GetMethod(
                "CloseOpenPaymentAsync",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);

            method.Should().NotBeNull();
        }

        [Fact]
        public async Task Given_A_Started_PayPal_Payment_When_Closing_Then_It_Completes()
        {
            Task task = NewProvider().CloseOpenPaymentAsync(NewContext("PAYPAL-ORDER-1"));

            await task;
            task.IsCompletedSuccessfully.Should().BeTrue();
        }

        [Fact]
        public async Task Given_A_Started_PayPal_Payment_When_Closing_Then_No_Http_Call_Is_Made()
        {
            await NewProvider().CloseOpenPaymentAsync(NewContext("PAYPAL-ORDER-1"));

            _http.CallLog.Should().BeEmpty();
        }

        [Theory]
        [InlineData("")]
        [InlineData(null)]
        public async Task Given_An_Empty_Or_Missing_PayPal_Order_Id_When_Closing_Then_It_Does_Not_Throw(string? payPalOrderId)
        {
            Func<Task> act = () => NewProvider().CloseOpenPaymentAsync(NewContext(payPalOrderId));

            await act.Should().NotThrowAsync();
        }

        [Fact]
        public async Task Given_A_Missing_PayPal_Order_Id_When_Closing_Then_No_Http_Call_Is_Made()
        {
            await NewProvider().CloseOpenPaymentAsync(NewContext(null));

            _http.CallLog.Should().BeEmpty();
        }

        private static PayPalCheckoutOneTimePaymentProvider NewProvider() => new(null!, null!);

        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private static T Create<T>(params object?[] args) => (T)Activator.CreateInstance(typeof(T), Flags, null, args, null)!;

        private static void Set(object target, string property, object? value)
            => target.GetType().GetProperty(property, Flags)!.SetValue(target, value);

        // Core's order and context types have internal constructors, so build them by reflection.
        private static PaymentProviderContext<PayPalCheckoutOneTimeSettings> NewContext(string? payPalOrderId)
        {
            var state = Create<OrderState>(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), true);
            Set(state, nameof(OrderState.OrderNumber), "ORDER-1");
            Set(state, nameof(OrderState.ShippingMethodId), Guid.NewGuid());
            Set(state, nameof(OrderState.TransactionAmount), ReadOnlyOrderTransactionAmount.ZeroValue(state.CurrencyId));
            Set(state, nameof(OrderState.TransactionId), payPalOrderId);

            var order = Create<OrderReadOnly>(state);
            var urls = Create<PaymentProviderUrlsContext>("https://shop.test/continue", "https://shop.test/cancel", "https://shop.test/error", "https://shop.test/callback");
            var baseCtx = Create<PaymentProviderContext>(order, new Dictionary<string, string>(), urls);

            return Create<PaymentProviderContext<PayPalCheckoutOneTimeSettings>>(baseCtx, new PayPalCheckoutOneTimeSettings());
        }
    }
}
