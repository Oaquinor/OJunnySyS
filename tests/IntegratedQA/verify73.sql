use qa5373;
select t.name, d.tablenumber, d.occupiedtable,d.ready,d.total,s.number,s.fiscalncf,s.cashsessionid is not null
from diningorders d join tenants t on t.id=d.tenantid left join sales s on s.id=d.saleid where d.tablenumber=73;
select p.name,w.quantity from warehousestocks w join products p on p.id=w.productid join warehouses h on w.warehouseid=h.id where h.code='MAIN' and p.sku='CAF-001';
select p.methodname,p.amount,p.cashreceived,p.reference from salepayments p join diningorders d on d.saleid=p.saleid where d.tablenumber=73;
select j.sourcetype,sum(l.debit),sum(l.credit),count(distinct j.id) from journalentries j join journalentrylines l on l.journalentryid=j.id join diningorders d on d.saleid=j.sourceid where d.tablenumber=73 group by j.sourcetype;
select m.quantitydelta,m.balanceafter,s.number from inventorymovements m join sales s on m.reference=s.number and m.tenantid=s.tenantid join diningorders d on d.saleid=s.id where d.tablenumber=73;
select count(*) from sales;
