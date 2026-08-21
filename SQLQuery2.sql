-- select * from dbo.AttendanceRecords where Month = 7 and LocationName = 'Mega Mall Manado';

SELECT LocationName,
       COUNT(DISTINCT EmpName) AS Employees,
       COUNT(*) AS AbsenceDays,
       COUNT(DISTINCT RecordKey) AS Records
FROM dbo.AbsenceDates
where AbsenceDate between '2026-07-27' and '2026-08-02' and LocationName = 'Aeon Bsd'
GROUP BY LocationName
ORDER BY COUNT(*) DESC;

	select LOCATIONNAME, count(distinct EmpName) Employees,
	count(*) as AbsenceDays
	from dbo.absenceDates 
	where AbsenceDate between '2026-07-27' and '2026-08-02' and LocationName = 'Aeon Bsd'
	group by LocationName;

select LocationName, sum(TOTAL) TOTAL, sum(A) as 'A', sum(B) as 'B', sum(C) as 'C', sum(D) as 'D', sum(E) as 'E', sum(F) as 'F', sum(G) as 'G'
from
(
	select LOCATIONNAME, count(distinct EmpName) TOTAL,0 as 'A', 0 'B', 0 'C', 0 'D', 0 'E', 0 'F', 0 'G'
	from dbo.absenceDates 
	where AbsenceDate between '2026-08-03' and '2026-08-09' 
	group by LocationName

	union all

	select LOCATIONNAME, 0 TOTAL,count(distinct EmpName) as 'A', 0 'B', 0 'C', 0 'D', 0 'E', 0 'F', 0 'G'
	from dbo.absenceDates 
	where AbsenceDate between '2026-08-03' and '2026-08-03' 
	group by LocationName

	union all

	select LOCATIONNAME, 0 TOTAL,0 as 'A', count(distinct EmpName)  'B', 0 'C', 0 'D', 0 'E', 0 'F', 0 'G'
	from dbo.absenceDates 
	where AbsenceDate between '2026-08-04' and '2026-08-04' 
	group by LocationName

	union all

	select LOCATIONNAME, 0 TOTAL,0 as 'A', 0 'B', count(distinct EmpName) 'C', 0 'D', 0 'E', 0 'F', 0 'G'
	from dbo.absenceDates 
	where AbsenceDate between '2026-08-05' and '2026-08-05' 
	group by LocationName

	union all

	select LOCATIONNAME, 0 TOTAL,0 as 'A', 0 'B', 0 'C', count(distinct EmpName) 'D', 0 'E', 0 'F', 0 'G'
	from dbo.absenceDates 
	where AbsenceDate between '2026-08-06' and '2026-08-06' 
	group by LocationName

	union all

	select LOCATIONNAME, 0 TOTAL,0 as 'A', 0 'B', 0 'C', 0 'D', count(distinct EmpName) 'E', 0 'F', 0 'G'
	from dbo.absenceDates 
	where AbsenceDate between '2026-08-07' and '2026-08-07' 
	group by LocationName

	union all

	select LOCATIONNAME, 0 TOTAL,0 as 'A', 0 'B', 0 'C', 0 'D', 0 'E', count(distinct EmpName) 'F', 0 'G'
	from dbo.absenceDates 
	where AbsenceDate between '2026-08-08' and '2026-08-08' 
	group by LocationName

	union all

	select LOCATIONNAME, 0 TOTAL,0 as 'A', 0 'B', 0 'C', 0 'D', 0 'E', 0 'F', count(distinct EmpName) 'G'
	from dbo.absenceDates 
	where AbsenceDate between '2026-08-09' and '2026-08-09' 
	group by LocationName
) X 
where locationname <> ''
group by LocationName 
