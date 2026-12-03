using System;
using System.IO;
using Jellyfin.Api.PayPerView;
using MediaBrowser.Common.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace Jellyfin.Api.Tests.PayPerView
{
    public class PayPerViewStoreTests : IDisposable
    {
        private static readonly Guid _userId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        private static readonly Guid _itemId = Guid.Parse("22222222-2222-2222-2222-222222222222");

        private readonly string _configDirectory;
        private readonly Mock<IApplicationPaths> _applicationPathsMock;
        private readonly PayPerViewStore _sut;

        public PayPerViewStoreTests()
        {
            _configDirectory = Path.Combine(Path.GetTempPath(), "jellyfin-ppv-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_configDirectory);

            _applicationPathsMock = new Mock<IApplicationPaths>();
            _applicationPathsMock.SetupGet(p => p.ConfigurationDirectoryPath).Returns(_configDirectory);

            _sut = new PayPerViewStore(_applicationPathsMock.Object, NullLogger<PayPerViewStore>.Instance);
        }

        public void Dispose()
        {
            if (Directory.Exists(_configDirectory))
            {
                Directory.Delete(_configDirectory, true);
            }
        }

        [Fact]
        public void HasActiveOrderShouldReturnFalseForExpiredRental()
        {
            _sut.AddOrder(CreatePaidOrder(7, DateTime.UtcNow.AddDays(-1)));

            Assert.False(_sut.HasActiveOrder(_userId, new[] { _itemId }, DateTime.UtcNow));
            Assert.False(_sut.HasPermanentOrder(_userId, new[] { _itemId }));
        }

        [Fact]
        public void HasActiveOrderShouldReturnTrueForActiveRental()
        {
            _sut.AddOrder(CreatePaidOrder(7, DateTime.UtcNow.AddDays(1)));

            Assert.True(_sut.HasActiveOrder(_userId, new[] { _itemId }, DateTime.UtcNow));
            Assert.False(_sut.HasPermanentOrder(_userId, new[] { _itemId }));
        }

        [Fact]
        public void HasPermanentOrderShouldReturnTrueForPermanentPurchase()
        {
            _sut.AddOrder(CreatePaidOrder(0, null));

            Assert.True(_sut.HasActiveOrder(_userId, new[] { _itemId }, DateTime.UtcNow));
            Assert.True(_sut.HasPermanentOrder(_userId, new[] { _itemId }));
        }

        [Fact]
        public void HasActiveOrderShouldIgnoreUnpaidOrdersAndOtherUsers()
        {
            var order = CreatePaidOrder(0, null);
            order.Status = PayPerViewOrderStatus.Pending;
            _sut.AddOrder(order);

            Assert.False(_sut.HasActiveOrder(_userId, new[] { _itemId }, DateTime.UtcNow));
            Assert.False(_sut.HasActiveOrder(Guid.NewGuid(), new[] { _itemId }, DateTime.UtcNow));
        }

        [Fact]
        public void HasActiveOrderShouldMatchAncestorOrders()
        {
            var ancestorId = Guid.Parse("33333333-3333-3333-3333-333333333333");
            var order = CreatePaidOrder(0, null);
            order.ItemId = ancestorId;
            _sut.AddOrder(order);

            Assert.True(_sut.HasActiveOrder(_userId, new[] { _itemId, ancestorId }, DateTime.UtcNow));
            Assert.False(_sut.HasActiveOrder(_userId, new[] { _itemId }, DateTime.UtcNow));
        }

        [Fact]
        public void GetPendingOrderShouldSeparateRentalFromPurchase()
        {
            var now = DateTime.UtcNow;
            _sut.AddOrder(CreatePendingOrder(false, now));
            _sut.AddOrder(CreatePendingOrder(true, now));

            var purchase = _sut.GetPendingOrder(_userId, _itemId, PayPerViewProviders.SendCrypto, false, now);
            var rental = _sut.GetPendingOrder(_userId, _itemId, PayPerViewProviders.SendCrypto, true, now);

            Assert.NotNull(purchase);
            Assert.Equal(0, purchase.RentalDays);
            Assert.NotNull(rental);
            Assert.Equal(7, rental.RentalDays);
        }

        [Fact]
        public void GetPendingOrderShouldIgnoreExpiredOrders()
        {
            var now = DateTime.UtcNow;
            var order = CreatePendingOrder(false, now);
            order.ExpiresAtUtc = now.AddMinutes(-1);
            _sut.AddOrder(order);

            Assert.Null(_sut.GetPendingOrder(_userId, _itemId, PayPerViewProviders.SendCrypto, false, now));
        }

        [Fact]
        public void RentalPricesShouldSurviveReload()
        {
            _sut.SetPrice(new PayPerViewItemPrice
            {
                ItemId = _itemId,
                PriceIdr = 10000m,
                PriceUsdt = 1.5m,
                RentalPriceIdr = 3000m,
                RentalPriceUsdt = 0.5m,
                RentalDays = 7
            });

            var reloaded = new PayPerViewStore(_applicationPathsMock.Object, NullLogger<PayPerViewStore>.Instance);
            var price = reloaded.GetPrice(_itemId);

            Assert.NotNull(price);
            Assert.Equal(10000m, price.PriceIdr);
            Assert.Equal(1.5m, price.PriceUsdt);
            Assert.Equal(3000m, price.RentalPriceIdr);
            Assert.Equal(0.5m, price.RentalPriceUsdt);
            Assert.Equal(7, price.RentalDays);
        }

        private static PayPerViewOrder CreatePaidOrder(int rentalDays, DateTime? accessExpiresAtUtc)
        {
            var now = DateTime.UtcNow;
            return new PayPerViewOrder
            {
                Id = Guid.NewGuid(),
                ItemId = _itemId,
                UserId = _userId,
                Provider = PayPerViewProviders.SendCrypto,
                Reference = "PPV-TEST0001",
                Amount = 1.5m,
                Currency = "USDT",
                RentalDays = rentalDays,
                Status = PayPerViewOrderStatus.Paid,
                CreatedAtUtc = now,
                ExpiresAtUtc = now,
                PaidAtUtc = now,
                AccessExpiresAtUtc = accessExpiresAtUtc
            };
        }

        private static PayPerViewOrder CreatePendingOrder(bool rental, DateTime now)
        {
            return new PayPerViewOrder
            {
                Id = Guid.NewGuid(),
                ItemId = _itemId,
                UserId = _userId,
                Provider = PayPerViewProviders.SendCrypto,
                Reference = "PPV-TEST0002",
                Amount = rental ? 0.5m : 1.5m,
                Currency = "USDT",
                RentalDays = rental ? 7 : 0,
                Status = PayPerViewOrderStatus.Pending,
                CreatedAtUtc = now,
                ExpiresAtUtc = now.AddMinutes(30)
            };
        }
    }
}
