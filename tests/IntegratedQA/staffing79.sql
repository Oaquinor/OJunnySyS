-- Solo en clon sintético tras hrcreate79.js. Simula paso de tiempo.
use qa5379;
update staffingrequests set RequiredBy='2026-12-01' where tenantid='00000000-0000-0000-0000-000000000001' and Title in ('QA79 Turno','QA79 Supervisión') and RequiredBy='2030-03-05';
select title,ownername,requiredby,status,vacancyid is not null from staffingrequests where title like 'QA79%';
select s.title,a.changedfieldsjson,a.actoruserid is not null from tenantauditevents a join staffingrequests s on s.id=a.entityid where s.title like 'QA79%' and a.action=1;
