use qa5380;
select p.sku,p.name,w.quantity,p.stockonhand,p.unitcost from products p join warehousestocks w on p.id=w.productid join warehouses h on h.id=w.warehouseid where h.code='MAIN' and p.sku like 'CAF-%';
select count(*) from inventorymovements;select count(*) from journalentries;select count(*) from sales;
select o.quantity,o.unitcost,o.executedatutc is not null,count(m.id) from manufacturingorders o left join inventorymovements m on m.reference=concat('OF-',replace(o.id,'-','')) and m.tenantid=o.tenantid group by o.id;
select reference,p.sku,m.quantitydelta,m.balanceafter from inventorymovements m join products p on p.id=m.productid where reference like 'OF-%';
select action, count(*) from tenantauditevents where entitytype='ManufacturingOrder' group by action;
