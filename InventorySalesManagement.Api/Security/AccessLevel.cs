namespace InventorySalesManagement.Api.Security;

/// <summary>
/// Defines the access level for AI assistant based on user authentication and role
/// </summary>
public enum AccessLevel
{
    /// <summary>User is not logged in - minimal access (public info only)</summary>
    Guest = 0,

    /// <summary>User is logged in as Sales Staff - moderate access (operational data)</summary>
    Staff = 1,

    /// <summary>User is logged in as Administrator - full access (system data)</summary>
    Admin = 2
}
