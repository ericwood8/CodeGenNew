namespace CodeGenNew.Core;

/// <summary> A table whose rows belong to the owner of one parent row: <c>E_TimeSheetDetail</c> through its <c>TimeSheetId</c> to <c>E_TimeSheet.EmployeeId</c>. </summary>
public sealed record OwnerLinkShape(string ParentTable, string ParentKey, string ForeignKey, string ParentOwner);
