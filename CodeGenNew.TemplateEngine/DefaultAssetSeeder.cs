using System.Reflection;
using CodeGenNew.Core;
using CodeGenNew.Core.Content;

namespace CodeGenNew.TemplateEngine;

public enum SeedOutcome
{
    /// <summary> File was missing and was created from the embedded default. Silent by design. </summary>
    Created,

    /// <summary> File was an unmodified copy of an older shipped version and was replaced by the newer one. </summary>
    Refreshed,

    /// <summary> File differs from the shipped one and was NOT ours to overwrite (customized, or unknown history);
    /// the shipped version was written beside it as "&lt;name&gt;.new" for the developer to diff/merge. </summary>
    KeptCustomized
}

public sealed record SeedNotice(string FileName, SeedOutcome Outcome, string Message);

/// <summary>
/// Makes both CodeGenNew.App and CodeGenNew.Cli "copy the EXE and go" deployable:
/// the Templates/*.tt(.config) files and SpecialLogicColumns.config are embedded resources baked
/// into each project's own assembly as a factory-default seed, and this class materializes them as real,
/// editable files on disk. Templates/Output directories are created the same way.
///
/// Per shipped file, comparing SHA-256 hashes of the file on disk, of the embedded copy, and of what this
/// class itself last wrote (remembered in Templates\SeededAssets.config):
///   - missing on disk                             -> create it (silent).
///   - on-disk == embedded                         -> nothing to do.
///   - on-disk == what we last wrote (!= embedded) -> the developer never touched it and a newer version
///                                                    shipped, so it is refreshed in place.
///   - anything else (edited, or no record of it)  -> NEVER overwritten; the shipped copy is written beside it
///                                                    as "&lt;name&gt;.new". This is also the outcome for a file from
///                                                    an install that predates SeededAssets.config, since there is
///                                                    no way to know whether it was customized.
/// Templates carry their version in the file name (SP_Save_v1.tt), so a new template version arrives as a new
/// file (SP_Save_v2.tt) and the older one is simply hidden from the menu by TemplateCatalog. This refresh
/// path is for shipped files that keep the same name (configs, SpecialLogicColumns.config, in-place fixes).
/// </summary>
public static class DefaultAssetSeeder
{
    private const string StateFileName = "SeededAssets.config";

    private static readonly string[] DefaultTemplateFileNames =
    [
        "SP_Insert_v1.tt", "SP_Insert_v1.tt.config",
        "SP_Update_v1.tt", "SP_Update_v1.tt.config",
        "SP_Delete_v1.tt", "SP_Delete_v1.tt.config",
        "SP_Save_v1.tt", "SP_Save_v1.tt.config",
        "SP_Load_v1.tt", "SP_Load_v1.tt.config",
        "SP_Lookup_v1.tt", "SP_Lookup_v1.tt.config",
        "SP_Clone_v1.tt", "SP_Clone_v1.tt.config",
        "SP_Junction_v1.tt", "SP_Junction_v1.tt.config",
        "SP_Search_v1.tt", "SP_Search_v1.tt.config",
        "API_Crud_v1.tt", "API_Crud_v1.tt.config",
        "API_Junction_v1.tt", "API_Junction_v1.tt.config",
        "API_JunctionTest_v1.tt", "API_JunctionTest_v1.tt.config",
        "API_Search_v1.tt", "API_Search_v1.tt.config",
        "CS_Entity_v1.tt", "CS_Entity_v1.tt.config",
        "CS_Dashboard_v1.tt", "CS_Dashboard_v1.tt.config",
        "CS_Validation_v1.tt", "CS_Validation_v1.tt.config",
        "CS_Enum_v1.tt", "CS_Enum_v1.tt.config",
        "CS_DbContext_v1.tt", "CS_DbContext_v1.tt.config",
        "SP_CreateSchema_v1.tt", "SP_CreateSchema_v1.tt.config",
        "SP_EnumCasts_v1.tt", "SP_EnumCasts_v1.tt.config",
        "SP_KeySequence_v1.tt", "SP_KeySequence_v1.tt.config",
        "SP_ForeignKeyIndexes_v1.tt", "SP_ForeignKeyIndexes_v1.tt.config",
        "SP_Dashboard_v1.tt", "SP_Dashboard_v1.tt.config",
        "SP_ReplicationTriggers_v1.tt", "SP_ReplicationTriggers_v1.tt.config",
        "SP_BulkUpdate_v1.tt", "SP_BulkUpdate_v1.tt.config",
        "CS_Dto_v1.tt", "CS_Dto_v1.tt.config",
        "CS_Mapper_v1.tt", "CS_Mapper_v1.tt.config",
        "CS_RoundTripTest_v1.tt", "CS_RoundTripTest_v1.tt.config",
        "CS_SerializationTest_v1.tt", "CS_SerializationTest_v1.tt.config",
        "CS_DataShapesTest_v1.tt", "CS_DataShapesTest_v1.tt.config",
        "CS_MapperlyTest_v1.tt", "CS_MapperlyTest_v1.tt.config",
        "CS_MapperlyMapper_v1.tt", "CS_MapperlyMapper_v1.tt.config",
        "CS_DataContractDto_v1.tt", "CS_DataContractDto_v1.tt.config",
        "CS_TypedDataRow_v1.tt", "CS_TypedDataRow_v1.tt.config",
        "CS_SerializationDtos_v1.tt", "CS_SerializationDtos_v1.tt.config",
        "API_OpenApi_v1.tt", "API_OpenApi_v1.tt.config",
        "MD_DataDictionary_v1.tt", "MD_DataDictionary_v1.tt.config",
        "MD_Erd_v1.tt", "MD_Erd_v1.tt.config",
        "RS_Struct_v1.tt", "RS_Struct_v1.tt.config",
        "RS_Repo_v1.tt", "RS_Repo_v1.tt.config",
        "RS_Routes_v1.tt", "RS_Routes_v1.tt.config",
        "RS_Junction_v1.tt", "RS_Junction_v1.tt.config",
        "RS_Csv_v1.tt", "RS_Csv_v1.tt.config",
        "RS_Gates_v1.tt", "RS_Gates_v1.tt.config",
        "RS_Validate_v1.tt", "RS_Validate_v1.tt.config",
        "RS_Test_v1.tt", "RS_Test_v1.tt.config",
        "RS_TestBodies_v1.tt", "RS_TestBodies_v1.tt.config",
        "RS_TestCsv_v1.tt", "RS_TestCsv_v1.tt.config",
        "RS_TestDashboard_v1.tt", "RS_TestDashboard_v1.tt.config",
        "RS_TestGates_v1.tt", "RS_TestGates_v1.tt.config",
        "RS_TestApprovals_v1.tt", "RS_TestApprovals_v1.tt.config",
        "RS_TestJunction_v1.tt", "RS_TestJunction_v1.tt.config",
        "RS_Dashboard_v1.tt", "RS_Dashboard_v1.tt.config",
        "RS_Mod_v1.tt", "RS_Mod_v1.tt.config",
        "CS_CqrsHandlers_v1.tt", "CS_CqrsHandlers_v1.tt.config",
        "CS_EfConfiguration_v1.tt", "CS_EfConfiguration_v1.tt.config",
        "API_Csv_v1.tt", "API_Csv_v1.tt.config",
        "API_OData_v1.tt", "API_OData_v1.tt.config",
        "TS_ODataService_v1.tt", "TS_ODataService_v1.tt.config",
        "TS_ODataComponent_v1.tt", "TS_ODataComponent_v1.tt.config",
        "TS_ODataDetailMasterComponent_v1.tt", "TS_ODataDetailMasterComponent_v1.tt.config",
        "TS_EssentialOData_v1.tt", "TS_EssentialOData_v1.tt.config",
        "TSX_ODataApi_v1.tt", "TSX_ODataApi_v1.tt.config",
        "TSX_ODataPage_v1.tt", "TSX_ODataPage_v1.tt.config",
        "TSX_ODataDetailMasterPage_v1.tt", "TSX_ODataDetailMasterPage_v1.tt.config",
        "TSX_EssentialOData_v1.tt", "TSX_EssentialOData_v1.tt.config",
        "TSX_EssentialAuth_v1.tt", "TSX_EssentialAuth_v1.tt.config",
        "API_UserDirectory_v1.tt", "API_UserDirectory_v1.tt.config",
        "MD_Postman_v1.tt", "MD_Postman_v1.tt.config",
        "MD_Bruno_v1.tt", "MD_Bruno_v1.tt.config",
        "PY_Dashboard_v1.tt", "PY_Dashboard_v1.tt.config",
        "PY_Model_v1.tt", "PY_Model_v1.tt.config",
        "PY_Schema_v1.tt", "PY_Schema_v1.tt.config",
        "PY_Routes_v1.tt", "PY_Routes_v1.tt.config",
        "PY_Validate_v1.tt", "PY_Validate_v1.tt.config",
        "PY_Junction_v1.tt", "PY_Junction_v1.tt.config",
        "PY_Csv_v1.tt", "PY_Csv_v1.tt.config",
        "PY_Gates_v1.tt", "PY_Gates_v1.tt.config",
        "PY_Mod_v1.tt", "PY_Mod_v1.tt.config",
        "PY_EssentialApp_v1.tt", "PY_EssentialApp_v1.tt.config",
        "PY_EssentialProject_v1.tt", "PY_EssentialProject_v1.tt.config",
        "PY_EssentialAuth_v1.tt", "PY_EssentialAuth_v1.tt.config",
        "PY_UserDirectory_v1.tt", "PY_UserDirectory_v1.tt.config",
        "BLZ_Model_v1.tt", "BLZ_Model_v1.tt.config",
        "BLZ_Client_v1.tt", "BLZ_Client_v1.tt.config",
        "BLZ_Page_v1.tt", "BLZ_Page_v1.tt.config",
        "BLZ_Screens_v1.tt", "BLZ_Screens_v1.tt.config",
        "BLZ_Dashboard_v1.tt", "BLZ_Dashboard_v1.tt.config",
        "BLZ_Junction_v1.tt", "BLZ_Junction_v1.tt.config",
        "BLZ_EssentialProject_v1.tt", "BLZ_EssentialProject_v1.tt.config",
        "BLZ_EssentialLayout_v1.tt", "BLZ_EssentialLayout_v1.tt.config",
        "BLZ_EssentialSupport_v1.tt", "BLZ_EssentialSupport_v1.tt.config",
        "BLZ_EssentialGit_v1.tt", "BLZ_EssentialGit_v1.tt.config",
        "BLZ_EssentialAuth_v1.tt", "BLZ_EssentialAuth_v1.tt.config",
        "BLZ_EssentialOData_v1.tt", "BLZ_EssentialOData_v1.tt.config",
        "BLZ_ODataClient_v1.tt", "BLZ_ODataClient_v1.tt.config",
        "BLZ_ODataPage_v1.tt", "BLZ_ODataPage_v1.tt.config",
        "BLZ_Test_v1.tt", "BLZ_Test_v1.tt.config",
        "BLZ_TestMenu_v1.tt", "BLZ_TestMenu_v1.tt.config",
        "BLZ_JunctionTest_v1.tt", "BLZ_JunctionTest_v1.tt.config",
        "BLZ_EssentialTests_v1.tt", "BLZ_EssentialTests_v1.tt.config",
        "UNO_Model_v1.tt", "UNO_Model_v1.tt.config",
        "UNO_Client_v1.tt", "UNO_Client_v1.tt.config",
        "UNO_MasterScreen_v1.tt", "UNO_MasterScreen_v1.tt.config",
        "UNO_DetailScreen_v1.tt", "UNO_DetailScreen_v1.tt.config",
        "UNO_DetailMasterScreen_v1.tt", "UNO_DetailMasterScreen_v1.tt.config",
        "UNO_Screens_v1.tt", "UNO_Screens_v1.tt.config",
        "UNO_Dashboard_v1.tt", "UNO_Dashboard_v1.tt.config",
        "UNO_GridColumns_v1.tt", "UNO_GridColumns_v1.tt.config",
        "UNO_JunctionEditor_v1.tt", "UNO_JunctionEditor_v1.tt.config",
        "UNO_EssentialOData_v1.tt", "UNO_EssentialOData_v1.tt.config",
        "UNO_ODataClient_v1.tt", "UNO_ODataClient_v1.tt.config",
        "UNO_ODataPage_v1.tt", "UNO_ODataPage_v1.tt.config",
        "UNO_EssentialProject_v1.tt", "UNO_EssentialProject_v1.tt.config",
        "UNO_EssentialApp_v1.tt", "UNO_EssentialApp_v1.tt.config",
        "UNO_EssentialControls_v1.tt", "UNO_EssentialControls_v1.tt.config",
        "UNO_EssentialSupport_v1.tt", "UNO_EssentialSupport_v1.tt.config",
        "UNO_EssentialGit_v1.tt", "UNO_EssentialGit_v1.tt.config",
        "UNO_EssentialAuth_v1.tt", "UNO_EssentialAuth_v1.tt.config",
        "RS_EssentialCargo_v1.tt", "RS_EssentialCargo_v1.tt.config",
        "RS_EssentialAuth_v1.tt", "RS_EssentialAuth_v1.tt.config",
        "RS_UserDirectory_v1.tt", "RS_UserDirectory_v1.tt.config",
        "RS_EssentialMain_v1.tt", "RS_EssentialMain_v1.tt.config",
        "RS_EssentialTauri_v1.tt", "RS_EssentialTauri_v1.tt.config",
        "RS_EssentialTests_v1.tt", "RS_EssentialTests_v1.tt.config",
        "MD_Dashboard_v1.tt", "MD_Dashboard_v1.tt.config",
        "CS_Validator_v1.tt", "CS_Validator_v1.tt.config",
        "API_Http_v1.tt", "API_Http_v1.tt.config",
        "CS_Faker_v1.tt", "CS_Faker_v1.tt.config",
        "CS_Seed_v1.tt", "CS_Seed_v1.tt.config",
        "CS_SeedData_v1.tt", "CS_SeedData_v1.tt.config",
        "CS_DtoInput_v1.tt", "CS_DtoInput_v1.tt.config",
        "FS_Entity_v1.tt", "FS_Entity_v1.tt.config",
        "FS_Rop_v1.tt", "FS_Rop_v1.tt.config",
        "WinUI3_DirectoryListing_v1.tt", "WinUI3_DirectoryListing_v1.tt.config",
        "WinUI3_EssentialApp_v1.tt", "WinUI3_EssentialApp_v1.tt.config",
        "WinUI3_EssentialControls_v1.tt", "WinUI3_EssentialControls_v1.tt.config",
        "WinUI3_EssentialMainWindow_v1.tt", "WinUI3_EssentialMainWindow_v1.tt.config",
        "WinUI3_EssentialProject_v1.tt", "WinUI3_EssentialProject_v1.tt.config",
        "TSX_EssentialShell_v1.tt", "TSX_EssentialShell_v1.tt.config",
        "TSX_EssentialStyles_v1.tt", "TSX_EssentialStyles_v1.tt.config",
        "TSX_EssentialSupport_v1.tt", "TSX_EssentialSupport_v1.tt.config",
        "TSX_EssentialBuild_v1.tt", "TSX_EssentialBuild_v1.tt.config",
        "TS_EssentialShell_v1.tt", "TS_EssentialShell_v1.tt.config",
        "TS_EssentialConfig_v1.tt", "TS_EssentialConfig_v1.tt.config",
        "TS_EssentialAuth_v1.tt", "TS_EssentialAuth_v1.tt.config",
        "TS_EssentialCrud_v1.tt", "TS_EssentialCrud_v1.tt.config",
        "TS_EssentialStyles_v1.tt", "TS_EssentialStyles_v1.tt.config",
        "API_EssentialProgram_v1.tt", "API_EssentialProgram_v1.tt.config",
        "API_EssentialJwt_v1.tt", "API_EssentialJwt_v1.tt.config",
        "API_EssentialApiBase_v1.tt", "API_EssentialApiBase_v1.tt.config",
        "API_EssentialCrudApi_v1.tt", "API_EssentialCrudApi_v1.tt.config",
        "CS_EssentialBase_v1.tt", "CS_EssentialBase_v1.tt.config",
        "CS_EssentialNameActive_v1.tt", "CS_EssentialNameActive_v1.tt.config",
        "TS_EssentialBuild_v1.tt", "TS_EssentialBuild_v1.tt.config",
        "API_EssentialLaunch_v1.tt", "API_EssentialLaunch_v1.tt.config",
        "API_EssentialTests_v1.tt", "API_EssentialTests_v1.tt.config",
        "API_Test_v1.tt", "API_Test_v1.tt.config",
        "SP_AuditTable_v1.tt", "SP_AuditTable_v1.tt.config",
        "SP_TemporalTable_v1.tt", "SP_TemporalTable_v1.tt.config",
        "SP_ApprovalTable_v1.tt", "SP_ApprovalTable_v1.tt.config",
        "SP_TenantIndex_v1.tt", "SP_TenantIndex_v1.tt.config",
        "SP_LogIndex_v1.tt", "SP_LogIndex_v1.tt.config",
        "SP_ArchiveJob_v1.tt", "SP_ArchiveJob_v1.tt.config",
        "SP_PartitionJob_v1.tt", "SP_PartitionJob_v1.tt.config",
        "API_Queue_v1.tt", "API_Queue_v1.tt.config",
        "API_Inbound_v1.tt", "API_Inbound_v1.tt.config",
        "API_TestInbound_v1.tt", "API_TestInbound_v1.tt.config",
        "API_Token_v1.tt", "API_Token_v1.tt.config",
        "PY_Token_v1.tt", "PY_Token_v1.tt.config",
        "RS_Token_v1.tt", "RS_Token_v1.tt.config",
        "API_PasswordReset_v1.tt", "API_PasswordReset_v1.tt.config",
        "PY_PasswordReset_v1.tt", "PY_PasswordReset_v1.tt.config",
        "RS_PasswordReset_v1.tt", "RS_PasswordReset_v1.tt.config",
        "TSX_PasswordReset_v1.tt", "TSX_PasswordReset_v1.tt.config",
        "TS_PasswordReset_v1.tt", "TS_PasswordReset_v1.tt.config",
        "BLZ_PasswordReset_v1.tt", "BLZ_PasswordReset_v1.tt.config",
        "BLZ_PasswordResetTest_v1.tt", "BLZ_PasswordResetTest_v1.tt.config",
        "TSX_Tokens_v1.tt", "TSX_Tokens_v1.tt.config",
        "TS_Tokens_v1.tt", "TS_Tokens_v1.tt.config",
        "BLZ_Tokens_v1.tt", "BLZ_Tokens_v1.tt.config",
        "UNO_Tokens_v1.tt", "UNO_Tokens_v1.tt.config",
        "WinUI3_Tokens_v1.tt", "WinUI3_Tokens_v1.tt.config",
        "API_TestTokens_v1.tt", "API_TestTokens_v1.tt.config",
        "API_Usage_v1.tt", "API_Usage_v1.tt.config",
        "PY_Usage_v1.tt", "PY_Usage_v1.tt.config",
        "RS_Usage_v1.tt", "RS_Usage_v1.tt.config",
        "API_TestUsage_v1.tt", "API_TestUsage_v1.tt.config",
        "API_TestContentApprovals_v1.tt", "API_TestContentApprovals_v1.tt.config",
        "TSX_Usage_v1.tt", "TSX_Usage_v1.tt.config",
        "TS_Usage_v1.tt", "TS_Usage_v1.tt.config",
        "BLZ_Usage_v1.tt", "BLZ_Usage_v1.tt.config",
        "UNO_Usage_v1.tt", "UNO_Usage_v1.tt.config",
        "WinUI3_Usage_v1.tt", "WinUI3_Usage_v1.tt.config",
        "API_RowShapes_v1.tt", "API_RowShapes_v1.tt.config", "TSX_ProductView_v1.tt", "TSX_ProductView_v1.tt.config", "TS_ProductView_v1.tt", "TS_ProductView_v1.tt.config", "BLZ_ProductView_v1.tt", "BLZ_ProductView_v1.tt.config", "BLZ_ProductViewTest_v1.tt", "BLZ_ProductViewTest_v1.tt.config", "TSX_StorefrontHome_v1.tt", "TSX_StorefrontHome_v1.tt.config", "TS_StorefrontHome_v1.tt", "TS_StorefrontHome_v1.tt.config", "BLZ_StorefrontHome_v1.tt", "BLZ_StorefrontHome_v1.tt.config", "BLZ_StorefrontHomeTest_v1.tt", "BLZ_StorefrontHomeTest_v1.tt.config", "TSX_OrderTrack_v1.tt", "TSX_OrderTrack_v1.tt.config", "TS_OrderTrack_v1.tt", "TS_OrderTrack_v1.tt.config", "BLZ_OrderTrack_v1.tt", "BLZ_OrderTrack_v1.tt.config", "BLZ_OrderTrackTest_v1.tt", "BLZ_OrderTrackTest_v1.tt.config", "API_Contact_v1.tt", "API_Contact_v1.tt.config", "API_PostalCodes_v1.tt", "API_PostalCodes_v1.tt.config", "PY_Contact_v1.tt", "PY_Contact_v1.tt.config", "RS_Contact_v1.tt", "RS_Contact_v1.tt.config", "TSX_Contact_v1.tt", "TSX_Contact_v1.tt.config", "TS_Contact_v1.tt", "TS_Contact_v1.tt.config", "BLZ_Contact_v1.tt", "BLZ_Contact_v1.tt.config", "BLZ_ContactTest_v1.tt", "BLZ_ContactTest_v1.tt.config", "TSX_AccessRequest_v1.tt", "TSX_AccessRequest_v1.tt.config", "TS_AccessRequest_v1.tt", "TS_AccessRequest_v1.tt.config", "BLZ_AccessRequest_v1.tt", "BLZ_AccessRequest_v1.tt.config", "BLZ_AccessRequestTest_v1.tt", "BLZ_AccessRequestTest_v1.tt.config", "WinUI3_QuoteRequest_v1.tt", "WinUI3_QuoteRequest_v1.tt.config", "UNO_QuoteRequest_v1.tt", "UNO_QuoteRequest_v1.tt.config", "API_QuoteIntake_v1.tt", "API_QuoteIntake_v1.tt.config", "PY_QuoteIntake_v1.tt", "PY_QuoteIntake_v1.tt.config", "RS_QuoteIntake_v1.tt", "RS_QuoteIntake_v1.tt.config", "TSX_QuoteRequest_v1.tt", "TSX_QuoteRequest_v1.tt.config", "TS_QuoteRequest_v1.tt", "TS_QuoteRequest_v1.tt.config", "BLZ_QuoteRequest_v1.tt", "BLZ_QuoteRequest_v1.tt.config", "BLZ_QuoteRequestTest_v1.tt", "BLZ_QuoteRequestTest_v1.tt.config", "API_Cart_v1.tt", "API_Cart_v1.tt.config", "API_TestCart_v1.tt", "API_TestCart_v1.tt.config", "API_TestCatalog_v1.tt", "API_TestCatalog_v1.tt.config", "PY_TestCart_v1.tt", "PY_TestCart_v1.tt.config", "RS_TestCart_v1.tt", "RS_TestCart_v1.tt.config", "PY_Cart_v1.tt", "PY_Cart_v1.tt.config", "RS_Cart_v1.tt", "RS_Cart_v1.tt.config", "TSX_Cart_v1.tt", "TSX_Cart_v1.tt.config", "TS_Cart_v1.tt", "TS_Cart_v1.tt.config", "BLZ_Cart_v1.tt", "BLZ_Cart_v1.tt.config", "BLZ_CartTest_v1.tt", "BLZ_CartTest_v1.tt.config", "WinUI3_Cart_v1.tt", "WinUI3_Cart_v1.tt.config", "WinUI3_StorefrontHome_v1.tt", "WinUI3_StorefrontHome_v1.tt.config", "UNO_Cart_v1.tt", "UNO_Cart_v1.tt.config", "UNO_StorefrontHome_v1.tt", "UNO_StorefrontHome_v1.tt.config",
        "WinUI3_Content_v1.tt", "WinUI3_Content_v1.tt.config",
        "WinUI3_Assets_v1.tt", "WinUI3_Assets_v1.tt.config",
        "API_Tenants_v1.tt", "API_Tenants_v1.tt.config",
        "API_Subscriptions_v1.tt", "API_Subscriptions_v1.tt.config",
        "API_Features_v1.tt", "API_Features_v1.tt.config",
        "API_TestFeatures_v1.tt", "API_TestFeatures_v1.tt.config",
        "PY_Subscriptions_v1.tt", "PY_Subscriptions_v1.tt.config",
        "PY_Features_v1.tt", "PY_Features_v1.tt.config",
        "RS_Features_v1.tt", "RS_Features_v1.tt.config",
        "RS_TestFeatures_v1.tt", "RS_TestFeatures_v1.tt.config",
        "PY_TestFeatures_v1.tt", "PY_TestFeatures_v1.tt.config",
        "RS_Subscriptions_v1.tt", "RS_Subscriptions_v1.tt.config",
        "TSX_Subscription_v1.tt", "TSX_Subscription_v1.tt.config",
        "TSX_Features_v1.tt", "TSX_Features_v1.tt.config",
        "TS_Subscription_v1.tt", "TS_Subscription_v1.tt.config",
        "TS_Features_v1.tt", "TS_Features_v1.tt.config",
        "UNO_Features_v1.tt", "UNO_Features_v1.tt.config",
        "WinUI3_Features_v1.tt", "WinUI3_Features_v1.tt.config",
        "BLZ_Subscription_v1.tt", "BLZ_Subscription_v1.tt.config",
        "BLZ_Features_v1.tt", "BLZ_Features_v1.tt.config",
        "BLZ_FeaturesTest_v1.tt", "BLZ_FeaturesTest_v1.tt.config",
        "UNO_Subscription_v1.tt", "UNO_Subscription_v1.tt.config",
        "WinUI3_Subscription_v1.tt", "WinUI3_Subscription_v1.tt.config",
        "BLZ_SubscriptionTest_v1.tt", "BLZ_SubscriptionTest_v1.tt.config",
        "API_TestSubscriptions_v1.tt", "API_TestSubscriptions_v1.tt.config",
        "API_TestTenants_v1.tt", "API_TestTenants_v1.tt.config",
        "WinUI3_TestSubscriptions_v1.tt", "WinUI3_TestSubscriptions_v1.tt.config",
        "PY_TestSubscriptions_v1.tt", "PY_TestSubscriptions_v1.tt.config",
        "PY_TestUsage_v1.tt", "PY_TestUsage_v1.tt.config",
        "RS_TestSubscriptions_v1.tt", "RS_TestSubscriptions_v1.tt.config",
        "RS_TestUsage_v1.tt", "RS_TestUsage_v1.tt.config",
        "PY_Queue_v1.tt", "PY_Queue_v1.tt.config",
        "PY_Assets_v1.tt", "PY_Assets_v1.tt.config",
        "PY_Links_v1.tt", "PY_Links_v1.tt.config",
        "RS_Links_v1.tt", "RS_Links_v1.tt.config",
        "PY_TestAssets_v1.tt", "PY_TestAssets_v1.tt.config",
        "RS_Assets_v1.tt", "RS_Assets_v1.tt.config",
        "RS_TestAssets_v1.tt", "RS_TestAssets_v1.tt.config",
        "PY_Inbound_v1.tt", "PY_Inbound_v1.tt.config",
        "PY_TestInbound_v1.tt", "PY_TestInbound_v1.tt.config",
        "PY_Tenants_v1.tt", "PY_Tenants_v1.tt.config",
        "RS_Tenants_v1.tt", "RS_Tenants_v1.tt.config",
        "RS_Queue_v1.tt", "RS_Queue_v1.tt.config",
        "RS_Inbound_v1.tt", "RS_Inbound_v1.tt.config",
        "RS_TestInbound_v1.tt", "RS_TestInbound_v1.tt.config",
        "RS_TestQueue_v1.tt", "RS_TestQueue_v1.tt.config",
        "RS_TestParties_v1.tt", "RS_TestParties_v1.tt.config", "RS_TestManufacturerNumbers_v1.tt", "RS_TestManufacturerNumbers_v1.tt.config", "RS_TestOrderQuantity_v1.tt", "RS_TestOrderQuantity_v1.tt.config",
        "RS_TestRates_v1.tt", "RS_TestRates_v1.tt.config",
        "RS_TestLedger_v1.tt", "RS_TestLedger_v1.tt.config",
        "PY_TestLedger_v1.tt", "PY_TestLedger_v1.tt.config",
        "RS_TestStock_v1.tt", "RS_TestStock_v1.tt.config",
        "PY_TestStock_v1.tt", "PY_TestStock_v1.tt.config",
        "API_TestShipment_v1.tt", "API_TestShipment_v1.tt.config", "PY_TestShipment_v1.tt", "PY_TestShipment_v1.tt.config", "RS_TestShipment_v1.tt", "RS_TestShipment_v1.tt.config",
        "RS_TestCatalog_v1.tt", "RS_TestCatalog_v1.tt.config",
        "PY_TestCatalog_v1.tt", "PY_TestCatalog_v1.tt.config",
        "RS_TestTax_v1.tt", "RS_TestTax_v1.tt.config",
        "RS_TestAllowance_v1.tt", "RS_TestAllowance_v1.tt.config",
        "PY_TestAllowance_v1.tt", "PY_TestAllowance_v1.tt.config",
        "RS_TestTotals_v1.tt", "RS_TestTotals_v1.tt.config",
        "PY_TestTotals_v1.tt", "PY_TestTotals_v1.tt.config",
        "PY_TestRates_v1.tt", "PY_TestRates_v1.tt.config",
        "PY_TestTax_v1.tt", "PY_TestTax_v1.tt.config",
        "RS_TestTenants_v1.tt", "RS_TestTenants_v1.tt.config",
        "PY_TestTenants_v1.tt", "PY_TestTenants_v1.tt.config",
        "PY_TestQueue_v1.tt", "PY_TestQueue_v1.tt.config",
        "PY_TestParties_v1.tt", "PY_TestParties_v1.tt.config", "PY_TestManufacturerNumbers_v1.tt", "PY_TestManufacturerNumbers_v1.tt.config", "PY_TestOrderQuantity_v1.tt", "PY_TestOrderQuantity_v1.tt.config",
        "PY_TestTokens_v1.tt", "PY_TestTokens_v1.tt.config",
        "RS_TestTokens_v1.tt", "RS_TestTokens_v1.tt.config",
        "API_Approvals_v1.tt", "API_Approvals_v1.tt.config",
        "TSX_Approvals_v1.tt", "TSX_Approvals_v1.tt.config",
        "PY_Approvals_v1.tt", "PY_Approvals_v1.tt.config",
        "PY_TestApprovals_v1.tt", "PY_TestApprovals_v1.tt.config",
        "RS_Approvals_v1.tt", "RS_Approvals_v1.tt.config",
        "TS_Approvals_v1.tt", "TS_Approvals_v1.tt.config",
        "BLZ_Approvals_v1.tt", "BLZ_Approvals_v1.tt.config",
        "UNO_Approvals_v1.tt", "UNO_Approvals_v1.tt.config",
        "WinUI3_Approvals_v1.tt", "WinUI3_Approvals_v1.tt.config",
        "WinUI3_Auth_v1.tt", "WinUI3_Auth_v1.tt.config",
        "WinUI3_Members_v1.tt", "WinUI3_Members_v1.tt.config",
        "TSX_People_v1.tt", "TSX_People_v1.tt.config",
        "TS_People_v1.tt", "TS_People_v1.tt.config",
        "BLZ_People_v1.tt", "BLZ_People_v1.tt.config",
        "BLZ_PeopleTest_v1.tt", "BLZ_PeopleTest_v1.tt.config",
        "UNO_People_v1.tt", "UNO_People_v1.tt.config",
        "WinUI3_TestApprovals_v1.tt", "WinUI3_TestApprovals_v1.tt.config",
        "UNO_TestApprovals_v1.tt", "UNO_TestApprovals_v1.tt.config",
        "BLZ_TestApprovals_v1.tt", "BLZ_TestApprovals_v1.tt.config",
        "CS_EssentialEditorConfig_v1.tt", "CS_EssentialEditorConfig_v1.tt.config",
        "TSX_EssentialGit_v1.tt", "TSX_EssentialGit_v1.tt.config",
        "TSX_EssentialDocker_v1.tt", "TSX_EssentialDocker_v1.tt.config",
        "TS_EssentialDocker_v1.tt", "TS_EssentialDocker_v1.tt.config",
        "TS_EssentialGit_v1.tt", "TS_EssentialGit_v1.tt.config",
        "API_Registration_v1.tt", "API_Registration_v1.tt.config",
        "API_Dashboard_v1.tt", "API_Dashboard_v1.tt.config",
        "API_Gates_v1.tt", "API_Gates_v1.tt.config",
        "TSX_Screens_v1.tt", "TSX_Screens_v1.tt.config",
        "TSX_GridSort_v1.tt", "TSX_GridSort_v1.tt.config",
        "TSX_GridColumns_v1.tt", "TSX_GridColumns_v1.tt.config",
        "TS_GridSort_v1.tt", "TS_GridSort_v1.tt.config",
        "BLZ_GridColumns_v1.tt", "BLZ_GridColumns_v1.tt.config",
        "TS_GridColumns_v1.tt", "TS_GridColumns_v1.tt.config",
        "TS_Screens_v1.tt", "TS_Screens_v1.tt.config",
        "WinUI3_Screens_v1.tt", "WinUI3_Screens_v1.tt.config",
        "WinUI3_DashboardPage_v1.tt", "WinUI3_DashboardPage_v1.tt.config",
        "WinUI3_Gates_v1.tt", "WinUI3_Gates_v1.tt.config",
        "WinUI3_GridColumns_v1.tt", "WinUI3_GridColumns_v1.tt.config",
        "CS_Repo_v1.tt", "CS_Repo_v1.tt.config",
        "CS_SearchQuery_v1.tt", "CS_SearchQuery_v1.tt.config",
        "TS_Model_v1.tt", "TS_Model_v1.tt.config",
        "TS_Validators_v1.tt", "TS_Validators_v1.tt.config",
        "TS_Service_v1.tt", "TS_Service_v1.tt.config",
        "TS_Component_v1.tt", "TS_Component_v1.tt.config",
        "TS_Dashboard_v1.tt", "TS_Dashboard_v1.tt.config",
        "TS_JunctionComponent_v1.tt", "TS_JunctionComponent_v1.tt.config",
        "WinUI3_JunctionEditor_v1.tt", "WinUI3_JunctionEditor_v1.tt.config",
        "WinUI3_MasterScreen_v1.tt", "WinUI3_MasterScreen_v1.tt.config",
        "WinUI3_DetailScreen_v1.tt", "WinUI3_DetailScreen_v1.tt.config",
        "WinUI3_DetailMasterScreen_v1.tt", "WinUI3_DetailMasterScreen_v1.tt.config",
        "WinUI3_SingleRowScreen_v1.tt", "WinUI3_SingleRowScreen_v1.tt.config",
        "UNO_SingleRowScreen_v1.tt", "UNO_SingleRowScreen_v1.tt.config",
        "WinUI3_Test_v1.tt", "WinUI3_Test_v1.tt.config",
        "WinUI3_EssentialTests_v1.tt", "WinUI3_EssentialTests_v1.tt.config",
        "UNO_Test_v1.tt", "UNO_Test_v1.tt.config",
        "UNO_EssentialTests_v1.tt", "UNO_EssentialTests_v1.tt.config",
        "TS_DetailMasterComponent_v1.tt", "TS_DetailMasterComponent_v1.tt.config",
        "TSX_Api_v1.tt", "TSX_Api_v1.tt.config",
        "TSX_Page_v1.tt", "TSX_Page_v1.tt.config",
        "TSX_LogPage_v1.tt", "TSX_LogPage_v1.tt.config",
        "TSX_Schema_v1.tt", "TSX_Schema_v1.tt.config",
        "TSX_Dashboard_v1.tt", "TSX_Dashboard_v1.tt.config",
        "PROTO_Message_v1.tt", "PROTO_Message_v1.tt.config",
        "TSX_DetailMasterPage_v1.tt", "TSX_DetailMasterPage_v1.tt.config",
        "TSX_JunctionPage_v1.tt", "TSX_JunctionPage_v1.tt.config"
    ];

    /// <returns> Only things a developer might want to know about (Refreshed / KeptCustomized), plus Created
    /// entries for completeness; callers decide what to show. </returns>
    public static IReadOnlyList<SeedNotice> EnsureDefaultAssets(
        string templatesDirectory, string specialLogicColumnsConfigPath, string outputDirectory, Assembly resourceAssembly)
    {
        Directory.CreateDirectory(templatesDirectory);
        Directory.CreateDirectory(outputDirectory);

        string statePath = Path.Combine(templatesDirectory, StateFileName);
        var state = LoadState(statePath);
        var stateBefore = new Dictionary<string, string>(state, StringComparer.OrdinalIgnoreCase);
        var notices = new List<SeedNotice>();

        string[] resourceNames = resourceAssembly.GetManifestResourceNames();
        foreach (string fileName in DefaultTemplateFileNames)
            Seed(Path.Combine(templatesDirectory, fileName), fileName, ReadResource(resourceAssembly, resourceNames, fileName), state, notices);

        string specialLogicFileName = Path.GetFileName(specialLogicColumnsConfigPath);
        Seed(specialLogicColumnsConfigPath, specialLogicFileName, ReadResource(resourceAssembly, resourceNames, specialLogicFileName), state, notices);

        if (!state.OrderBy(kv => kv.Key).SequenceEqual(stateBefore.OrderBy(kv => kv.Key)))
            SaveState(statePath, state);

        return notices;
    }

    private static void Seed(
        string destinationPath, string fileName, byte[]? shipped, Dictionary<string, string> state, List<SeedNotice> notices)
    {
        if (shipped is null)
            return; // no embedded default for this file (shouldn't happen for the fixed list above).

        string shippedHash = shipped.Sha256Hex();

        if (!File.Exists(destinationPath))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
            File.WriteAllBytes(destinationPath, shipped);
            state[fileName] = shippedHash;
            notices.Add(new SeedNotice(fileName, SeedOutcome.Created, $"Created {fileName}."));
            return;
        }

        string diskHash = File.ReadAllBytes(destinationPath).Sha256Hex();

        if (diskHash.EqualsIgnoreCase(shippedHash))
        {
            state[fileName] = shippedHash; // up to date; remember it so a future shipped change can refresh it
            return;
        }

        if (state.TryGetValue(fileName, out string? lastWrittenHash) && diskHash.EqualsIgnoreCase(lastWrittenHash))
        {
            File.WriteAllBytes(destinationPath, shipped);
            state[fileName] = shippedHash;
            notices.Add(new SeedNotice(fileName, SeedOutcome.Refreshed,
                $"Updated {fileName} to the newer shipped version (your copy was unmodified)."));
            return;
        }

        // Customized, or we have no record of what this file was: never overwrite. Offer the shipped copy alongside.
        string newPath = destinationPath + ".new";
        if (!File.Exists(newPath) || !File.ReadAllBytes(newPath).Sha256Hex().EqualsIgnoreCase(shippedHash))
        {
            File.WriteAllBytes(newPath, shipped);
            notices.Add(new SeedNotice(fileName, SeedOutcome.KeptCustomized,
                $"{fileName} differs from the shipped version and was left alone; the shipped version is in {Path.GetFileName(newPath)} for you to compare or merge."));
        }
    }

    private static byte[]? ReadResource(Assembly assembly, string[] resourceNames, string fileName)
    {
        string? resourceName = resourceNames.FirstOrDefault(n => n.EndsWithIgnoreCase("." + fileName)
                                                                 || n.EqualsIgnoreCase(fileName));
        if (resourceName is null)
            return null;

        using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
            return null;

        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    private static Dictionary<string, string> LoadState(string statePath)
    {
        var state = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(statePath))
            return state;

        foreach (string rawLine in File.ReadAllLines(statePath))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
                continue;

            int pipeIndex = line.IndexOf('|');
            if (pipeIndex > 0)
                state[line[..pipeIndex].Trim()] = line[(pipeIndex + 1)..].Trim();
        }

        return state;
    }

    private static void SaveState(string statePath, Dictionary<string, string> state)
    {
        var lines = new List<string>
        {
            "# SeededAssets.config -- written by CodeGenNew. Do not edit by hand.",
            "# For each shipped file: the SHA-256 of the content CodeGenNew last wrote there. If the file on disk still",
            "# matches, you haven't customized it, so a newer shipped version may replace it. If it doesn't match, your",
            "# copy is never overwritten (the shipped version is written next to it as <name>.new instead).",
            "# Delete this file to make CodeGenNew treat every existing file as possibly customized.",
            "# Format: FileName|SHA256"
        };
        lines.AddRange(state.OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase).Select(kv => $"{kv.Key}|{kv.Value}"));
        File.WriteAllLines(statePath, lines);
    }
}
