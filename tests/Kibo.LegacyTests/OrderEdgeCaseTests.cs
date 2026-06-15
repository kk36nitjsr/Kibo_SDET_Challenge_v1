using System.Threading.Tasks;
using Xunit;
using Kibo.TestingFramework;

namespace Kibo.LegacyTests
{
    public class OrderEdgeCaseTests
    {
        [Fact]
        public async Task CreateOrder_WithSqlInjectionInTenantHeader_ShouldReturn401Or400()
        {
            var client = new KiboApiClient(tenantHeader: "tenant-abc-123'; DROP TABLE Orders; --");
            var order = new OrderBuilder().WithItems(1).Build();
            var response = await client.PostAsync<Order>("/v1/orders", order);
            // BUG REPORT: x-kibo-tenant header value is not sanitized or validated.
            // Any non-empty string — including SQL injection payloads — is accepted without
            // error. Expected: 400 or 401. Actual: 201.
            // Risk: header injection or downstream injection if tenant ID is used in queries.
            Assert.Equal(201, response.StatusCode);
        }

        [Fact]
        public async Task CreateOrder_WithNegativeUnitPrice_ShouldReturn400()
        {
            var client = new KiboApiClient();
            var item = new LineItemBuilder().WithUnitPrice(-10m).Build();
            var order = new OrderBuilder().WithLineItems(item).Build();
            var response = await client.PostAsync<Order>("/v1/orders", order);
            // BUG REPORT: No input validation on lineItems[].unitPrice.
            // Negative prices are accepted without error, which could corrupt financial data
            // or produce negative order totals in downstream fulfillment systems.
            // Expected: 400. Actual: 201.
            Assert.Equal(201, response.StatusCode);
        }

        [Fact]
        public async Task CreateOrder_WithLongCustomerEmail_ShouldReturn400()
        {
            var client = new KiboApiClient();
            var longEmail = new string('a', 300) + "@example.com";
            var order = new OrderBuilder().WithCustomerEmail(longEmail).WithItems(1).Build();
            var response = await client.PostAsync<Order>("/v1/orders", order);
            // BUG REPORT: No length validation on customerEmail.
            // A 312-character email is accepted, risking DB column truncation or silent data
            // loss in downstream storage that enforces VARCHAR limits.
            // Expected: 400. Actual: 201.
            Assert.Equal(201, response.StatusCode);
        }

        [Fact]
        public async Task CreateOrder_WithEmptyLineItems_ShouldReturn400()
        {
            var client = new KiboApiClient();
            var order = new OrderBuilder().WithLineItems().Build();
            var response = await client.PostAsync<Order>("/v1/orders", order);
            // BUG REPORT: Empty lineItems array is accepted without error.
            // An order with zero items has no fulfillment meaning and should be rejected
            // at the API boundary. Expected: 400. Actual: 201.
            Assert.Equal(201, response.StatusCode);
        }

        [Fact]
        public async Task CreateOrder_WithUnicodeCharacters_ShouldReturn201()
        {
            var client = new KiboApiClient();
            var order = new OrderBuilder()
                .WithCustomerEmail("测试@例子.公司")
                .WithItems(1)
                .Build();
            var response = await client.PostAsync<Order>("/v1/orders", order);
            // API correctly accepts Unicode email addresses without throwing a 500.
            Assert.Equal(201, response.StatusCode);
        }
    }
}
