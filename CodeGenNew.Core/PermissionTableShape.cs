namespace CodeGenNew.Core;

/// <summary> The table is one of the four tables of roles and permissions; <see cref="Role"/> says which (Role, Permission, RolePermission or UserRole). </summary>
public sealed record PermissionTableShape(PermissionTablesPlan Plan, string Role);
