# Input Data

Input data provides per-iteration values for a scenario. 
Standard tests use input data to determine how many times the scenario runs 
(once if no input data is defined, otherwise once per input item), 
while load tests run the number of iterations defined by their simulations. 
For load tests, input data is reused and fed multiple times when the number of iterations 
exceeds the number of input data items.

Both simple types (e.g. `string`, `int`) and complex types (custom classes, records, DTOs) are supported.

---

## Static Input Data

```csharp
.InputData("Laptop", "Keyboard", "Monitor")
```

## Static Input Data (Complex Type)

```csharp
.InputData(
    new Product { Id = Guid.NewGuid(), Name = "Laptop", Price = 999.99m },
    new Product { Id = Guid.NewGuid(), Name = "Keyboard", Price = 49.99m }
)
```

## Input Data from Function (Sync)

```csharp
.InputDataFromList((context) =>
{
    return new List<object> { "Laptop", "Keyboard", "Monitor" };
})
```

## Input Data from Function (Async)

```csharp
.InputDataFromList(async (context) =>
{
    var products = await productService.GetAllProducts();
    return products.Cast<object>().ToList();
})
```

---

## Input Data Behaviors

Control how input data is consumed:

```csharp
.InputDataBehavior(InputDataBehavior.Loop)              // Sequential (default)
.InputDataBehavior(InputDataBehavior.Random)            // Random selection
.InputDataBehavior(InputDataBehavior.LoopThenRandom)    // Loop first, then random (load tests)
.InputDataBehavior(InputDataBehavior.LoopThenRepeatLast) // Loop, then repeat last item (load tests)
```

---

## Accessing Input Data

```csharp
.Step("Use Input Data", context =>
{
    var productName = context.InputData<string>();
    context.Logger.LogInformation($"Processing product: {productName}");
})
```

---

## Customizing Input Data Display

For **standard tests**, input data is displayed in console output and HTML reports. Override `ToString()` to customize how it appears:

```csharp
public class Product
{
    public Guid Id { get; set; }
    public string Name { get; set; }
    public decimal Price { get; set; }
    
    public override string ToString()
    {
        return $"Product: {Name} (${Price})";
    }
}
```

Without overriding `ToString()`, the output shows the fully qualified type name (e.g., `SampleApp.WebApp.Models.Product`).

### Show Selected Properties as a Table

A type with many properties gives a long `ToString()` line. To show only some properties, implement
`IReportableInputData`. Return the properties as key-value pairs:

```csharp
public class Customer : IReportableInputData
{
    public string Name { get; set; }
    public string Country { get; set; }
    public string Plan { get; set; }
    // ... many more properties

    public KeyValueList ToReportProperties() => new()
    {
        { "Name", Name },
        { "Plan", Plan }
    };
}
```

`TestReport.xml` writes the pairs in `<InputDataProperties>`. Cockpit shows them as a table on the iteration.
The HTML report and the console still show `ToString()`.

> **Note**: Load tests do not display individual input data values in reports.

---

## Input Data from CSV File

Load input data from a CSV file using `context.Files.LoadFromCsv<T>()`. Column headers are matched to properties of `T` by name (case-insensitive).

```csharp
.InputDataFromList(async (context) =>
{
    return await context.Files.LoadFromCsv<Product>("TestData/products.csv");
})
```

Example CSV (`TestData/products.csv`):
```csv
Name,Price
Laptop,999.99
Keyboard,49.99
Monitor,299.99
```

Supported property types include `string`, `int`, `long`, `float`, `double`, `decimal`, `bool`, `char`, `Guid`, `DateTime`, `DateTimeOffset`, `TimeSpan`, enums, arrays (`;`-separated), `List<T>` (`;`-separated), and complex types (deserialized as JSON).

---

## Input Data from JSON File

Load input data from a JSON file using `context.Files.LoadFromJson<T>()`. The file contents are deserialized as a `List<T>`.

```csharp
.InputDataFromList(async (context) =>
{
    return await context.Files.LoadFromJson<Product>("TestData/products.json");
})
```

Example JSON (`TestData/products.json`):
```json
[
  { "Name": "Laptop", "Price": 999.99 },
  { "Name": "Keyboard", "Price": 49.99 },
  { "Name": "Monitor", "Price": 299.99 }
]
```

---

[← Back to Table of Contents](README.md)
