use qa5375;
select t.name, d.tablenumber, d.occupiedtable,d.ready,d.total,s.number,s.fiscalncf,s.cashsessionid is not null
from diningorders d join tenants t on t.id=d.tenantid left join sales s on s.id=d.saleid where d.tablenumber=75;
select p.name,w.quantity from warehousestocks w join products p on p.id=w.productid join warehouses h on w.warehouseid=h.id where h.code='MAIN' and p.sku in ('CAF-001','CAF-002');
select p.methodname,p.amount,p.cashreceived,p.reference from salepayments p join diningorders d on d.saleid=p.saleid where d.tablenumber=75;
select j.sourcetype,sum(l.debit),sum(l.credit),count(distinct j.id) from journalentries j join journalentrylines l on l.journalentryid=j.id join diningorders d on d.saleid=j.sourceid where d.tablenumber=75 group by j.sourcetype;
select m.quantitydelta,m.balanceafter,s.number from inventorymovements m join sales s on m.reference=s.number and m.tenantid=s.tenantid join diningorders d on d.saleid=s.id where d.tablenumber=75;
select count(*) from sales;
select d.revision,json_length(d.linesjson),s.subtotal,s.taxamount,s.total from diningorders d left join sales s on d.saleid=s.id where d.tablenumber=75;
select sum(p.amount) from salepayments p join sales s on s.id=p.saleid join cashsessions c on c.id=s.cashsessionid where c.status=0 and p.type=0;
