use qa5372;
select count(*) sales from sales;
select d.tablenumber,d.ready,d.stations,d.occupiedtable,s.number,s.subtotal,s.taxamount,s.total,s.fiscalncf,p.amount,p.cashreceived,s.cashsessionid is not null from diningorders d left join sales s on s.id=d.saleid left join salepayments p on p.saleid=s.id;
select p.sku,m.quantitydelta,m.balanceafter,m.reference from inventorymovements m join products p on p.id=m.productid order by m.createdatutc desc limit 2;
select j.sourcetype,sum(l.debit),sum(l.credit) from journalentries j join journalentrylines l on l.journalentryid=j.id join diningorders d on d.saleid=j.sourceid group by j.id;
