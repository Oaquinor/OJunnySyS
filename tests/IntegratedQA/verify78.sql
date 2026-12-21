use qa5378;
select count(*) from sales;
select p.sku,p.name,w.quantity,p.stockonhand from products p join warehousestocks w on p.id=w.productid join warehouses h on h.id=w.warehouseid where h.code='MAIN' and p.sku like 'CAF-%';
select s.number,l.sku,l.unitcost,l.diningrecipeid is not null,s.total,p.amount from sales s join saleline l on l.saleid=s.id join salepayments p on p.saleid=s.id where s.number in ('V-MAIN-000021','V-MAIN-000022');
select m.reference,p.sku,m.quantitydelta,m.balanceafter from inventorymovements m join products p on p.id=m.productid where m.reference in ('V-MAIN-000021','V-MAIN-000022');
select s.number,sum(l.debit),sum(l.credit),sum(if(l.accountcode='5000',l.debit,0)) from journalentries j join journalentrylines l on l.journalentryid=j.id join sales s on s.id=j.sourceid where s.number in ('V-MAIN-000021','V-MAIN-000022') group by s.number;
select count(*) from inventorymovements;select count(*) from journalentries;select count(*) from salepayments;
select tablenumber,occupiedtable,total,ready from diningorders where tablenumber in (78,82);
