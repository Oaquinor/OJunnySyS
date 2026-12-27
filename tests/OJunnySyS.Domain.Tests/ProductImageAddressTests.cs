using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class ProductImageAddressTests
{
    [TestMethod]
    public void Uploaded_tenant_scoped_product_image_path_is_accepted()
    {
        const string imagePath = "/media/products/87b8680334734bcd9e88825fda1b1317.png";

        var product = new Product(Guid.NewGuid(), "QA-IMAGE", "Producto QA", "QA", 75m, 0, imageUrl: imagePath);

        Assert.AreEqual(imagePath, product.ImageUrl);
    }

    [TestMethod]
    public void Product_image_rejects_arbitrary_relative_paths_and_non_http_schemes()
    {
        Assert.Throws<DomainException>(() => new Product(Guid.NewGuid(), "QA-IMAGE", "Producto QA", "QA", 75m, 0, imageUrl: "/media/products/../private.png"));
        Assert.Throws<DomainException>(() => new Product(Guid.NewGuid(), "QA-IMAGE", "Producto QA", "QA", 75m, 0, imageUrl: "javascript:alert(1)"));
    }
}
