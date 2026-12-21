use qa5376;
select t.name,d.occupiedtable,d.total,d.ready,d.revision,json_extract(d.linesjson,'$[*].PaidSaleId') from diningorders d join tenants t on t.id=d.tenantid where d.tablenumber=76;
select p.name,w.quantity from warehousestocks w join products p on p.id=w.productid join warehouses h on w.warehouseid=h.id where h.code='MAIN' and p.sku in ('CAF-001','CAF-002');
select count(*) from sales;
select s.number,s.subtotal,s.taxamount,s.total,s.fiscalncf,p.amount,p.cashreceived,m.quantitydelta,m.balanceafter,s.cashsessionid is not null from sales s join salepayments p on p.saleid=s.id join inventorymovements m on m.reference=s.number and m.tenantid=s.tenantid where s.number in ('V-MAIN-000017','V-MAIN-000018');
select s.number,j.sourcetype,count(distinct j.id),sum(l.debit),sum(l.credit) from journalentries j join journalentrylines l on l.journalentryid=j.id join sales s on s.id=j.sourceid where s.number in ('V-MAIN-000017','V-MAIN-000018') group by s.number,j.sourcetype;
