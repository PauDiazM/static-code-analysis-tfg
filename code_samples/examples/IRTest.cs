using System;

namespace Test
{
    public class Vehicle
    {
        public int Speed;
        private readonly string name;

        public int Id { get; set; }

        public string Name { get; private set; }
    }
}