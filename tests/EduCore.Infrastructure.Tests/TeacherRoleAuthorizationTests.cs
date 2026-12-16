using EduCore.Application.Common;
using EduCore.Contracts.Common;
using EduCore.Domain.Common;
using Xunit;

namespace EduCore.Infrastructure.Tests;

public sealed class TeacherRoleAuthorizationTests
{
    [Fact]
    public void Teacher_defaults_are_group_scoped_and_exclude_finance_and_group_management()
    {
        Assert.Contains(PermissionNames.GroupsRead, PermissionCatalog.ForRole(MembershipRole.Teacher));
        Assert.Contains(PermissionNames.StudentsRosterRead, PermissionCatalog.ForRole(MembershipRole.Teacher));
        Assert.DoesNotContain(PermissionNames.GroupsWrite, PermissionCatalog.ForRole(MembershipRole.Teacher));
        Assert.DoesNotContain(PermissionNames.StudentsWrite, PermissionCatalog.ForRole(MembershipRole.Teacher));
        Assert.DoesNotContain(PermissionNames.FinanceRead, PermissionCatalog.ForRole(MembershipRole.Teacher));
        Assert.DoesNotContain(PermissionNames.FinanceWrite, PermissionCatalog.ForRole(MembershipRole.Teacher));
    }

    [Fact]
    public void Finance_and_admin_permissions_cannot_be_granted_to_teacher_role()
    {
        var financeRead = Assert.Throws<DomainException>(() =>
            PermissionCatalog.Normalize([PermissionNames.FinanceRead], MembershipRole.Teacher));
        var groupWrite = Assert.Throws<DomainException>(() =>
            PermissionCatalog.Normalize([PermissionNames.GroupsWrite], MembershipRole.Teacher));

        Assert.Equal("INVALID_PERMISSION", financeRead.Code);
        Assert.Equal("INVALID_PERMISSION", groupWrite.Code);
    }

    [Fact]
    public void Teacher_parent_contact_and_content_permissions_are_opt_in()
    {
        var permissions = PermissionCatalog.Normalize(
            [PermissionNames.StudentsParentsRead, PermissionNames.ContentWrite], MembershipRole.Teacher);

        Assert.Equal(2, permissions.Count);
        Assert.Contains(PermissionNames.StudentsParentsRead, permissions);
        Assert.Contains(PermissionNames.ContentWrite, permissions);
        Assert.DoesNotContain(PermissionNames.StudentsParentsRead, PermissionCatalog.ForRole(MembershipRole.Teacher));
        Assert.DoesNotContain(PermissionNames.ContentWrite, PermissionCatalog.ForRole(MembershipRole.Teacher));
    }
}
