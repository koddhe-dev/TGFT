namespace Domain.Users;

/// <summary>
/// User role, hierarchical: Admin > Contributeur > Membre (see CLAUDE.md §Users).
/// Member names match the MySQL ENUM('Admin','Contributeur','Membre') exactly, so Dapper
/// maps the column by name. Ordinal values encode the hierarchy for rank comparisons.
/// </summary>
public enum Role
{
    Membre = 0,
    Contributeur = 1,
    Admin = 2,
}
