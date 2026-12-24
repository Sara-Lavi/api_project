using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApiProject.Entities;
using ApiProject.Repositories;
using Microsoft.EntityFrameworkCore;
using Moq;
using Moq.EntityFrameworkCore;

namespace ApiProject.Tests.UnitTests.Repositories
{
    public class ProductRepositoryUnitTests
    {
        private readonly Mock<NespressoContext> _contextMock;
        private readonly ProductRepository _productRepository;

        public ProductRepositoryUnitTests()
        {
            _contextMock = new Mock<NespressoContext>(new DbContextOptions<NespressoContext>());
            _productRepository = new ProductRepository(_contextMock.Object);
            _contextMock.Setup(context => context.Products).ReturnsDbSet(new List<Product>
            {
                new Product { Id = 1, ProductName = "Espresso Capsules", Description = "Strong coffee", Price = 30, CategoryId = 1 },
                new Product { Id = 2, ProductName = "Lungo Capsules", Description = "Mild coffee", Price = 25, CategoryId = 1 },
                new Product { Id = 3, ProductName = "Vertuo Machine", Description = "Coffee machine", Price = 600, CategoryId = 2 },
                new Product { Id = 4, ProductName = "Milk Frother", Description = "Milk foam", Price = 300, CategoryId = 3 }
            });
        }

        [Fact]
        public async Task GetAsync_NoFilters_ReturnsAllProductsOrderedByPrice()
        {
            var (products, total) = await _productRepository.GetAsync(null, null, new int?[0], null, null, 1, 10);

            Assert.Equal(new[] { 2, 1, 4, 3 }, products.Select(product => product.Id));
            Assert.Equal(4, total);
        }

        [Fact]
        public async Task GetAsync_FilterByNameAndCategory_ReturnsOnlyMatchingProducts()
        {
            var (products, total) = await _productRepository.GetAsync("Capsules", null, new int?[] { 1 }, null, null, 1, 10);

            Assert.Equal(new[] { 2, 1 }, products.Select(product => product.Id));
            Assert.Equal(2, total);
        }

        [Fact]
        public async Task GetAsync_PriceRange_ReturnsProductsInsideRange()
        {
            var (products, total) = await _productRepository.GetAsync(null, null, new int?[0], 26, 400, 1, 10);

            Assert.Equal(new[] { 1, 4 }, products.Select(product => product.Id));
            Assert.Equal(2, total);
        }

        [Fact]
        public async Task GetAsync_SecondPage_ReturnsNextProductsAndTotalOfAllMatches()
        {
            var (products, total) = await _productRepository.GetAsync(null, null, new int?[0], null, null, 2, 3);

            Assert.Equal(new[] { 3 }, products.Select(product => product.Id));
            Assert.Equal(4, total);
        }

        [Fact]
        public async Task GetAsync_NoMatches_ReturnsEmptyListAndZeroTotal()
        {
            var (products, total) = await _productRepository.GetAsync("Tea", null, new int?[0], null, null, 1, 10);

            Assert.Empty(products);
            Assert.Equal(0, total);
        }

        [Fact]
        public async Task GetByIdAsync_ExistingId_ReturnsProduct()
        {
            Product? product = await _productRepository.GetByIdAsync(3);

            Assert.NotNull(product);
            Assert.Equal("Vertuo Machine", product.ProductName);
        }

        [Fact]
        public async Task GetByIdAsync_UnknownId_ReturnsNull()
        {
            Product? product = await _productRepository.GetByIdAsync(99);

            Assert.Null(product);
        }
    }
}
