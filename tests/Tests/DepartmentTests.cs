using Monitorizare.Server.Data;
using Monitorizare.Server.Reports;

namespace Monitorizare.Tests;

public class DepartmentTests
{
    [Fact]
    public async Task AddDepartment_AndAssignEmployee()
    {
        using var server = new TestServer();
        var emp = server.AddEmployee("Ana", informed: true);
        var c = await server.LoggedInAsync();

        await server.PostFormAsync(c, "/Departments?handler=Add", new() { ["Name"] = "Vânzări" }, "/Departments");
        var dept = server.WithDb(db => db.Departments.Single());
        Assert.Equal("Vânzări", dept.Name);

        await server.PostFormAsync(c, $"/Employees?handler=Assign&id={emp.Id}", new() { ["departmentId"] = dept.Id.ToString() }, "/Employees");
        Assert.Equal(dept.Id, server.WithDb(db => db.Employees.Single().DepartmentId));
    }

    [Fact]
    public async Task Dashboard_FilterByDepartment_LimitsRows()
    {
        var (db, conn) = TestDb.Create();
        using var _ = conn;
        var d = new Department { Name = "Vânzări" };
        db.Departments.Add(d);
        db.SaveChanges();
        db.Employees.Add(new Employee { Name = "InVanzari", AgentToken = "a", IsInformed = true, DepartmentId = d.Id, LastSeenUtc = DateTime.UtcNow });
        db.Employees.Add(new Employee { Name = "FaraDept", AgentToken = "b", IsInformed = true, LastSeenUtc = DateTime.UtcNow });
        db.SaveChanges();

        var live = await new DashboardService(db, new ReportService(db)).GetLiveAsync(DateTime.UtcNow, d.Id);

        Assert.Equal("InVanzari", live.Single().Name);
    }
}
