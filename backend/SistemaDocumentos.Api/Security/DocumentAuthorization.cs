namespace SistemaDocumentos.Api.Security;

public static class DocumentAuthorization
{
    public const string CanManageUsers = "CanManageUsers";
    public const string CanViewAudit = "CanViewAudit";
    public const string Administrador = "Administrador";
    public const string Disenador = "Diseñador";
    public const string Emisor = "Emisor";
    public const string Consulta = "Consulta";

    public const string AdminOnly = "AdminOnly";
    public const string CanManageDocumentStatus = "CanManageDocumentStatus";
    public const string CanManageCatalogs = "CanManageCatalogs";
    public const string CanManageSigners = "CanManageSigners";
    public const string CanSelectSigners = "CanSelectSigners";
    public const string CanManageTemplates = "CanManageTemplates";
    public const string CanViewTemplates = "CanViewTemplates";
    public const string CanIssueDocuments = "CanIssueDocuments";
    public const string CanViewDocuments = "CanViewDocuments";
}
