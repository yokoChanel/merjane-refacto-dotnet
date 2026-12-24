using Microsoft.EntityFrameworkCore;
using Moq;
using Moq.EntityFrameworkCore;
using Refacto.DotNet.Controllers.Database.Context;
using Refacto.DotNet.Controllers.Entities;
using Refacto.DotNet.Controllers.Services;
using Refacto.DotNet.Controllers.Services.Impl;

namespace Refacto.DotNet.Controllers.Tests.Services
{
    public class MyUnitTests
    {
        private readonly Mock<INotificationService> _mockNotificationService;
        private readonly Mock<AppDbContext> _mockDbContext;
        private readonly Mock<DbSet<Product>> _mockDbSet;
        private readonly ProductService _productService;

        public MyUnitTests()
        {
            _mockNotificationService = new Mock<INotificationService>();
            _mockDbContext = new Mock<AppDbContext>();
            _mockDbSet = new Mock<DbSet<Product>>();
            _ = _mockDbContext.Setup(x => x.Products).ReturnsDbSet(Array.Empty<Product>());
            _productService = new ProductService(_mockNotificationService.Object, _mockDbContext.Object);
        }

        [Fact]
        public void Test()
        {
            // GIVEN
            Product product = new()
            {
                LeadTime = 15,
                Available = 0,
                Type = "NORMAL",
                Name = "RJ45 Cable"
            };

            // WHEN
            _productService.NotifyDelay(product.LeadTime, product);

            // THEN
            Assert.Equal(0, product.Available);
            Assert.Equal(15, product.LeadTime);
            _mockDbContext.Verify(ctx => ctx.SaveChanges(), Times.Once());
            _mockNotificationService.Verify(service => service.SendDelayNotification(product.LeadTime, product.Name), Times.Once());
        }

        [Fact]
        public void ProcessNormalProductShouldDecreaseAvailableStock()
        {
            Product product = new()
            {
                LeadTime = 15,
                Available = 2,
                Type = "NORMAL",
                Name = "USB Cable"
            };

            _productService.ProcessProduct(product);

            Assert.Equal(1, product.Available);
            _mockDbContext.Verify(ctx => ctx.SaveChanges(), Times.Once());
        }

        [Fact]
        public void ProcessNormalProductShouldNotifyDelayWhenOutOfStock()
        {
            Product product = new()
            {
                LeadTime = 15,
                Available = 0,
                Type = "NORMAL",
                Name = "USB Dongle"
            };

            _productService.ProcessProduct(product);

            Assert.Equal(0, product.Available);
            _mockNotificationService.Verify(
                service => service.SendDelayNotification(15, "USB Dongle"),
                Times.Once());
        }

        [Fact]
        public void ProcessNormalProductShouldNotNotifyWhenLeadTimeIsMissing()
        {
            Product product = new()
            {
                LeadTime = 0,
                Available = 0,
                Type = "NORMAL",
                Name = "USB Dongle"
            };

            _productService.ProcessProduct(product);

            _mockNotificationService.Verify(
                service => service.SendDelayNotification(It.IsAny<int>(), It.IsAny<string>()),
                Times.Never());
        }

        [Fact]
        public void ProcessSeasonalProductShouldDecreaseStockInSeason()
        {
            Product product = new()
            {
                LeadTime = 15,
                Available = 2,
                Type = "SEASONAL",
                Name = "Watermelon",
                SeasonStartDate = DateTime.Now.AddDays(-2),
                SeasonEndDate = DateTime.Now.AddDays(58)
            };

            _productService.ProcessProduct(product);

            Assert.Equal(1, product.Available);
            _mockDbContext.Verify(ctx => ctx.SaveChanges(), Times.Once());
        }

        [Fact]
        public void ProcessSeasonalProductShouldNotifyWhenBeforeSeasonStarts()
        {
            Product product = new()
            {
                LeadTime = 15,
                Available = 2,
                Type = "SEASONAL",
                Name = "Grapes",
                SeasonStartDate = DateTime.Now.AddDays(180),
                SeasonEndDate = DateTime.Now.AddDays(240)
            };

            _productService.ProcessProduct(product);

            _mockNotificationService.Verify(
                service => service.SendOutOfStockNotification("Grapes"),
                Times.Once());
        }

        [Fact]
        public void ProcessSeasonalProductShouldBeUnavailableWhenLeadTimeExceedsSeason()
        {
            Product product = new()
            {
                LeadTime = 30,
                Available = 0,
                Type = "SEASONAL",
                Name = "Strawberries",
                SeasonStartDate = DateTime.Now.AddDays(-2),
                SeasonEndDate = DateTime.Now.AddDays(10)
            };

            _productService.ProcessProduct(product);

            Assert.Equal(0, product.Available);
            _mockNotificationService.Verify(
                service => service.SendOutOfStockNotification("Strawberries"),
                Times.Once());
        }

        [Fact]
        public void ProcessExpirableProductShouldDecreaseStockBeforeExpiry()
        {
            Product product = new()
            {
                Available = 2,
                Type = "EXPIRABLE",
                Name = "Butter",
                ExpiryDate = DateTime.Now.AddDays(26)
            };

            _productService.ProcessProduct(product);

            Assert.Equal(1, product.Available);
            _mockDbContext.Verify(ctx => ctx.SaveChanges(), Times.Once());
        }

        [Fact]
        public void ProcessExpirableProductShouldNotifyAndClearStockAfterExpiry()
        {
            Product product = new()
            {
                Available = 2,
                Type = "EXPIRABLE",
                Name = "Milk",
                ExpiryDate = DateTime.Now.AddDays(-2)
            };

            _productService.ProcessProduct(product);

            Assert.Equal(0, product.Available);
            _mockNotificationService.Verify(
                service => service.SendExpirationNotification("Milk", product.ExpiryDate.Value),
                Times.Once());
        }
    }
}
