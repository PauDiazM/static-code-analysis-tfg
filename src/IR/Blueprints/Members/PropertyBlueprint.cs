using IR.Blueprints;
    using IR.Blueprints.Expressions;
    using IR.Blueprints.References;

    namespace IR.Blueprints.Members;

    public class PropertyBlueprint : NamedBlueprint, IMember
    {
        private readonly List<string> _modifiers = [];

        public PropertyBlueprint(
            string name,
            Guid containerId,
            TypeReference type)
            : base(name)
        {
            Type = type ?? throw new ArgumentNullException(nameof(type));
            ContainerId = containerId != Guid.Empty
                ? containerId
                : throw new ArgumentException("Container ID cannot be empty.", nameof(containerId));
        }

        public TypeReference Type { get; }
        public ExpressionBlueprint? InitialValue { get; set; }

        public Guid ContainerId { get; }

        public PropertyAccessorBlueprint? Getter { get; private set; }

        public PropertyAccessorBlueprint? Setter { get; private set; }

        public IReadOnlyList<string> Modifiers => _modifiers;

        public override IEnumerable<Blueprint> GetChildren()
        {
            if (InitialValue is not null)
            {
                yield return InitialValue;
            }

            if (Getter is not null)
            {
                yield return Getter;
            }

            if (Setter is not null && !ReferenceEquals(Setter, Getter))
            {
                yield return Setter;
            }
        }

        public void AddModifier(string modifier)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modifier);
            _modifiers.Add(modifier);
        }

        public void SetGetter(PropertyAccessorBlueprint getter)
        {
            ArgumentNullException.ThrowIfNull(getter);
            if (getter.AccessorKind != PropertyAccessorKind.Get)
            {
                throw new ArgumentException("The getter accessor must have kind Get.", nameof(getter));
            }

            Getter = getter;
        }

        public void SetSetter(PropertyAccessorBlueprint setter)
        {
            ArgumentNullException.ThrowIfNull(setter);
            if (setter.AccessorKind is not (PropertyAccessorKind.Set or PropertyAccessorKind.Init))
            {
                throw new ArgumentException("The setter accessor must have kind Set or Init.", nameof(setter));
            }

            Setter = setter;
        }
    }
