using System;
using System.Collections.Generic;
using System.Linq;

namespace DesignPatterns
{
    // ============= SINGLETON PATTERN =============
    /// <summary>
    /// Thread-safe Singleton implementation with lazy initialization
    /// </summary>
    public sealed class DatabaseConnection
    {
        private static readonly Lazy<DatabaseConnection> instance = 
            new Lazy<DatabaseConnection>(() => new DatabaseConnection());
        
        private DatabaseConnection()
        {
            Console.WriteLine("Database connection initialized");
        }

        public static DatabaseConnection Instance => instance.Value;

        public void Query(string sql)
        {
            Console.WriteLine($"Executing: {sql}");
        }
    }

    // ============= FACTORY PATTERN =============
    public interface INotification
    {
        void Send(string message);
    }

    public class EmailNotification : INotification
    {
        public void Send(string message) => Console.WriteLine($"[EMAIL] {message}");
    }

    public class SMSNotification : INotification
    {
        public void Send(string message) => Console.WriteLine($"[SMS] {message}");
    }

    public class PushNotification : INotification
    {
        public void Send(string message) => Console.WriteLine($"[PUSH] {message}");
    }

    public class NotificationFactory
    {
        public static INotification CreateNotification(string type)
        {
            return type.ToLower() switch
            {
                "email" => new EmailNotification(),
                "sms" => new SMSNotification(),
                "push" => new PushNotification(),
                _ => throw new ArgumentException($"Unknown notification type: {type}")
            };
        }
    }

    // ============= OBSERVER PATTERN =============
    public interface IObserver
    {
        void Update(string message);
    }

    public interface ISubject
    {
        void Attach(IObserver observer);
        void Detach(IObserver observer);
        void Notify(string message);
    }

    public class WeatherStation : ISubject
    {
        private List<IObserver> observers = new List<IObserver>();
        private double temperature;

        public double Temperature
        {
            get => temperature;
            set
            {
                temperature = value;
                Notify($"Temperature changed to {temperature}°C");
            }
        }

        public void Attach(IObserver observer) => observers.Add(observer);
        public void Detach(IObserver observer) => observers.Remove(observer);
        public void Notify(string message)
        {
            foreach (var observer in observers)
            {
                observer.Update(message);
            }
        }
    }

    public class WeatherDisplay : IObserver
    {
        private string name;
        public WeatherDisplay(string name) => this.name = name;
        public void Update(string message) => Console.WriteLine($"[{name}] {message}");
    }

    // ============= STRATEGY PATTERN =============
    public interface IPaymentStrategy
    {
        void Pay(decimal amount);
    }

    public class CreditCardPayment : IPaymentStrategy
    {
        private string cardNumber;
        public CreditCardPayment(string cardNumber) => this.cardNumber = cardNumber;
        public void Pay(decimal amount) => Console.WriteLine($"Paid ${amount} with credit card ****{cardNumber.Substring(cardNumber.Length - 4)}");
    }

    public class PayPalPayment : IPaymentStrategy
    {
        private string email;
        public PayPalPayment(string email) => this.email = email;
        public void Pay(decimal amount) => Console.WriteLine($"Paid ${amount} via PayPal ({email})");
    }

    public class CryptoPayment : IPaymentStrategy
    {
        private string wallet;
        public CryptoPayment(string wallet) => this.wallet = wallet;
        public void Pay(decimal amount) => Console.WriteLine($"Paid ${amount} with crypto to {wallet}");
    }

    public class ShoppingCart
    {
        private IPaymentStrategy paymentStrategy;

        public void SetPaymentStrategy(IPaymentStrategy strategy)
        {
            paymentStrategy = strategy;
        }

        public void Checkout(decimal amount)
        {
            if (paymentStrategy == null)
            {
                throw new InvalidOperationException("Payment strategy not set");
            }
            paymentStrategy.Pay(amount);
        }
    }

    // ============= DECORATOR PATTERN =============
    public interface ICoffee
    {
        string GetDescription();
        decimal GetCost();
    }

    public class SimpleCoffee : ICoffee
    {
        public string GetDescription() => "Simple Coffee";
        public decimal GetCost() => 2.00m;
    }

    public abstract class CoffeeDecorator : ICoffee
    {
        protected ICoffee coffee;
        public CoffeeDecorator(ICoffee coffee) => this.coffee = coffee;
        public virtual string GetDescription() => coffee.GetDescription();
        public virtual decimal GetCost() => coffee.GetCost();
    }

    public class MilkDecorator : CoffeeDecorator
    {
        public MilkDecorator(ICoffee coffee) : base(coffee) { }
        public override string GetDescription() => coffee.GetDescription() + ", Milk";
        public override decimal GetCost() => coffee.GetCost() + 0.50m;
    }

    public class SugarDecorator : CoffeeDecorator
    {
        public SugarDecorator(ICoffee coffee) : base(coffee) { }
        public override string GetDescription() => coffee.GetDescription() + ", Sugar";
        public override decimal GetCost() => coffee.GetCost() + 0.25m;
    }

    public class WhipCreamDecorator : CoffeeDecorator
    {
        public WhipCreamDecorator(ICoffee coffee) : base(coffee) { }
        public override string GetDescription() => coffee.GetDescription() + ", Whip Cream";
        public override decimal GetCost() => coffee.GetCost() + 0.75m;
    }

    // ============= DEMO PROGRAM =============
    class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("=== DESIGN PATTERNS DEMONSTRATION ===\n");

            // SINGLETON
            Console.WriteLine("--- SINGLETON PATTERN ---");
            var db1 = DatabaseConnection.Instance;
            var db2 = DatabaseConnection.Instance;
            Console.WriteLine($"Same instance? {ReferenceEquals(db1, db2)}");
            db1.Query("SELECT * FROM users");
            Console.WriteLine();

            // FACTORY
            Console.WriteLine("--- FACTORY PATTERN ---");
            INotification email = NotificationFactory.CreateNotification("email");
            INotification sms = NotificationFactory.CreateNotification("sms");
            email.Send("Your order has shipped!");
            sms.Send("Your OTP is 123456");
            Console.WriteLine();

            // OBSERVER
            Console.WriteLine("--- OBSERVER PATTERN ---");
            WeatherStation station = new WeatherStation();
            station.Attach(new WeatherDisplay("Display 1"));
            station.Attach(new WeatherDisplay("Display 2"));
            station.Temperature = 25.5;
            station.Temperature = 30.0;
            Console.WriteLine();

            // STRATEGY
            Console.WriteLine("--- STRATEGY PATTERN ---");
            ShoppingCart cart = new ShoppingCart();
            cart.SetPaymentStrategy(new CreditCardPayment("1234567890123456"));
            cart.Checkout(99.99m);
            cart.SetPaymentStrategy(new PayPalPayment("user@example.com"));
            cart.Checkout(49.50m);
            Console.WriteLine();

            // DECORATOR
            Console.WriteLine("--- DECORATOR PATTERN ---");
            ICoffee coffee = new SimpleCoffee();
            Console.WriteLine($"{coffee.GetDescription()} = ${coffee.GetCost()}");

            coffee = new MilkDecorator(coffee);
            Console.WriteLine($"{coffee.GetDescription()} = ${coffee.GetCost()}");

            coffee = new SugarDecorator(coffee);
            coffee = new WhipCreamDecorator(coffee);
            Console.WriteLine($"{coffee.GetDescription()} = ${coffee.GetCost()}");
        }
    }
}

/*
COMPILE & RUN:
--------------
csc DesignPatterns.cs
./DesignPatterns.exe

PATTERNS IMPLEMENTED:
---------------------
1. Singleton - Thread-safe database connection
2. Factory - Notification system
3. Observer - Weather station with multiple displays
4. Strategy - Payment methods for shopping cart
5. Decorator - Coffee with dynamic add-ons
*/
