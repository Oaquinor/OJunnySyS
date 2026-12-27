use qa5381;
select t.name,count(distinct j.id),count(l.id),sum(l.debit),sum(l.credit),sum(if(c.type=3,l.credit-l.debit,0)),sum(if(c.type=4,l.debit-l.credit,0)),sum(if(c.type in(3,4),l.credit-l.debit,0)) from tenants t join journalentries j on j.tenantid=t.id join journalentrylines l on j.id=l.journalentryid and l.tenantid=t.id join chartaccounts c on c.id=l.accountid where j.entrydate between '2026-01-01' and '2026-12-31' and j.status=0 group by t.name;
select tenantid,count(*),sum(totaldebit),sum(totalcredit) from journalentries group by tenantid;
select tenantid,periodstart,isclosed,revision from accountingperiodcontrols order by periodstart;
select count(*) from chartaccounts;select count(*) from tenantauditevents where EntityType in ('JournalEntry','JournalEntryLine','AccountingPeriodControl','ChartAccount');
