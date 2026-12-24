using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApiProject.Entities;
using ApiProject.Repositories;
using ApiProject.Services;
using Moq;

namespace ApiProject.Tests.UnitTests.Services
{
    public class ProductServiceTests
    {
        private readonly Mock<IProductRepository> _productRepositoryMock;
        private readonly ProductService _productService;

        public ProductServiceTests()
        {
            _productRepositoryMock = new Mock<IProductRepository>();
            _productService = new ProductService(_productRepositoryMock.Object);
        }

        [Fact]
        public async Task GetAsync_WithFilters_PassesFiltersToRepositoryAndReturnsResult()
        {
            int?[] categoriesId = { 1 };
            List<Product> repositoryProducts = new List<Product> { new Product { Id = 1, ProductName = "Espresso Capsules" } };
            _productRepositoryMock
                .Setup(repository => repository.GetAsync("Espresso", "Strong", categoriesId, 10, 50, 2, 5))
                .ReturnsAsync((repositoryProducts, 6));

            var (products, total) = await _productService.GetAsync("Espresso", "Strong", categoriesId, 10, 50, 2, 5);

            Assert.Same(repositoryProducts, products);
            Assert.Equal(6, total);
        }

        [Fact]
        public async Task GetAsync_NoMatches_ReturnsEmptyListAndZeroTotal()
        {
            _productRepositoryMock
                .Setup(repository => repository.GetAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<int?[]>(), It.IsAny<int?>(), It.IsAny<int?>(), It.IsAny<int>(), It.IsAny<int>()))
                .ReturnsAsync((new List<Product>(), 0));

            var (products, total) = await _productService.GetAsync("Tea", null, new int?[0], null, null, 1, 10);

            Assert.Empty(products);
            Assert.Equal(0, total);
        }

        [Fact]
        public async Task GetByIdAsync_ExistingId_ReturnsProduct()
        {
            Product existingProduct = new Product { Id = 3 };
            _productRepositoryMock.Setup(repository => repository.GetByIdAsync(3)).ReturnsAsync(existingProduct);

            Product? product = await _productService.GetByIdAsync(3);

            Assert.Same(existingProduct, product);
        }

        [Fact]
        public async Task GetByIdAsync_UnknownId_ReturnsNull()
        {
            _productRepositoryMock.Setup(repository => repository.GetByIdAsync(It.IsAny<int>())).ReturnsAsync((Product?)null);

            Product? product = await _productService.GetByIdAsync(99);

            Assert.Null(product);
        }
    }
}
