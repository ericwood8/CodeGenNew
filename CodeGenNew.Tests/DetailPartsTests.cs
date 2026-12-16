using CodeGenNew.Core;

namespace CodeGenNew.Tests;

/// <summary> Which child tables count as the lines, items or details of their parent. </summary>
[TestClass]
public class DetailPartsTests
{
    [TestMethod]
    [DataRow("PurchaseOrderLine", "PurchaseOrder", "")]
    [DataRow("OptimoRoute_OrderSchedulingInfoDetail", "OptimoRoute_OrderSchedulingInfoHeader", "")]
    [DataRow("MatrixLineItem_Staging", "Matrix", "")]
    [DataRow("DeletedWebOrderLines", "WebOrder", "")]
    [DataRow("CustomerShippingMemoLink", "CustomerShippingMemoItem", "CustomerShippingMemo")]
    [DataRow("WebOrderItemAcknowledgement", "WebOrderItem", "WebOrder")]
    public void A_child_named_as_a_part_of_its_parent_is_one(string child, string parent, string grandparent) =>
        Assert.IsTrue(DetailParts.IsPart(child, parent, grandparent.Length > 0 ? [grandparent] : []));

    [TestMethod]
    [DataRow("PurchaseOrderNotes", "PurchaseOrder", "")]
    [DataRow("CustomerContact", "Customer", "")]
    [DataRow("CustomerWHItemMovement", "CustomerWarehouseItem", "CustomerWarehouse")]
    [DataRow("KitchenItem", "Kit", "")]
    [DataRow("SalesOrderLine", "PurchaseOrderLine", "PurchaseOrder")]
    public void Any_other_child_is_not(string child, string parent, string grandparent) =>
        Assert.IsFalse(DetailParts.IsPart(child, parent, grandparent.Length > 0 ? [grandparent] : []));
}
