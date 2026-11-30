using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class ProductVariantTests
{
    [TestMethod]
    public void Product_StoresVariantDetailsAndBuildsDisplayName()
    {
        var product = new Product(Guid.NewGuid(), "TSHIRT-BLU-M", "Camiseta", "Ropa", 850m, 4,
            variantFamily: " Camiseta deportiva ", variantLabel: " Azul · Talla M ");

        Assert.AreEqual("Camiseta deportiva", product.VariantFamily);
        Assert.AreEqual("Azul · Talla M", product.VariantLabel);
        Assert.AreEqual("Camiseta · Azul · Talla M", product.DisplayName);
    }

    [TestMethod]
    public void Product_RejectsIncompleteOrOversizedVariantDetails()
    {
        Assert.Throws<DomainException>(() => new Product(Guid.NewGuid(), "TSHIRT-BLU-M", "Camiseta", "Ropa", 850m, 0,
            variantFamily: "Camiseta deportiva"));
        Assert.Throws<DomainException>(() => new Product(Guid.NewGuid(), "TSHIRT-BLU-M", "Camiseta", "Ropa", 850m, 0,
            variantFamily: "Camiseta deportiva", variantLabel: new string('A', 161)));
    }
}
