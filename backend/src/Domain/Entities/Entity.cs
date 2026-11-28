namespace Domain.Entities;

public abstract class Entity
{
    // Assigned by the database when the entity is first persisted; zero while transient.
    public long Id { get; protected set; }
}
