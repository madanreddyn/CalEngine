#!/usr/bin/env python3
"""
Basic usage example for the Memcal Formula Engine.

This example demonstrates:
1. Creating a data model
2. Defining formulas at different levels
3. Ingesting data
4. Running calculations
5. Querying results
"""

import polars as pl

from src.models.schema import Column, ColumnType
from src.engine.core import FormulaEngine


def main():
    # Initialize the engine
    engine = FormulaEngine()

    # Step 1: Create a data model
    print("=" * 60)
    print("Step 1: Creating data model...")
    print("=" * 60)

    schema = engine.create_table(
        name="sales",
        columns=[
            Column(name="id", type=ColumnType.INT),
            Column(name="region", type=ColumnType.STRING, indexed=True),
            Column(name="product", type=ColumnType.STRING),
            Column(name="amount", type=ColumnType.FLOAT),
            Column(name="cost", type=ColumnType.FLOAT),
            Column(name="quantity", type=ColumnType.INT),
        ],
        description="Sales transactions",
    )

    print(f"Created table: {schema.name} (id={schema.id})")
    print(f"Columns: {[c.name for c in schema.columns]}")

    # Step 2: Define formulas
    print("\n" + "=" * 60)
    print("Step 2: Defining formulas...")
    print("=" * 60)

    formulas = engine.update_formulas(
        schema.id,
        # Row-level calculations
        row_formulas=[
            "margin = amount - cost",                    # Basic arithmetic
            "margin_pct = margin / amount",              # Percentage
            "unit_price = amount / quantity",            # Division
            "profit_score = margin * quantity",          # Compound
        ],
        # Group-level aggregations
        group_formulas=[
            {
                "expression": "SUM(amount) BY region",
                "group_by": ["region"],
                "name": "region_revenue",
            },
            {
                "expression": "AVG(margin_pct) BY region",
                "group_by": ["region"],
                "name": "region_avg_margin",
            },
            {
                "expression": "SUM(amount) BY product",
                "group_by": ["product"],
                "name": "product_revenue",
            },
        ],
        # Table-level aggregations
        table_formulas=[
            "total_revenue = SUM(amount)",
            "total_margin = SUM(margin)",
            "avg_margin_pct = AVG(margin_pct)",
        ],
    )

    print(f"Defined {len(formulas.get_all_formulas())} formulas")
    print("Row formulas:", [f.name for f in formulas.row_formulas])
    print("Group formulas:", [f.name for f in formulas.group_formulas])
    print("Table formulas:", [f.name for f in formulas.table_formulas])

    # Step 3: Ingest data
    print("\n" + "=" * 60)
    print("Step 3: Ingesting data...")
    print("=" * 60)

    data = pl.DataFrame({
        "id": [1, 2, 3, 4, 5, 6, 7, 8],
        "region": ["West", "East", "West", "East", "West", "East", "North", "North"],
        "product": ["Widget", "Widget", "Gadget", "Gadget", "Widget", "Gadget", "Widget", "Gadget"],
        "amount": [100.0, 200.0, 150.0, 300.0, 250.0, 180.0, 220.0, 170.0],
        "cost": [30.0, 60.0, 45.0, 90.0, 75.0, 54.0, 66.0, 51.0],
        "quantity": [10, 20, 15, 30, 25, 18, 22, 17],
    })

    rows = engine.ingest_data(schema.id, data)
    print(f"Ingested {rows} rows")
    print("\nRaw data:")
    print(data)

    # Step 4: Run calculations
    print("\n" + "=" * 60)
    print("Step 4: Running calculations...")
    print("=" * 60)

    result = engine.calculate(schema.id)
    print(f"Calculation completed in {result.execution_time_ms:.2f}ms")
    print(f"Calculated columns: {result.calculated_columns}")

    # Step 5: Query results
    print("\n" + "=" * 60)
    print("Step 5: Querying results...")
    print("=" * 60)

    # Get all calculated data
    df = engine.get_results(schema.id)
    print("\nFull results:")
    print(df)

    # Get specific columns
    print("\nSelected columns (margin analysis):")
    margin_df = engine.get_results(
        schema.id,
        columns=["region", "product", "amount", "margin", "margin_pct"],
    )
    print(margin_df)

    # Get table-level aggregates
    print("\nTable aggregates:")
    aggregates = engine.get_table_aggregates(schema.id)
    for name, value in aggregates.items():
        print(f"  {name}: {value:.2f}")

    # Step 6: Update formulas and recalculate
    print("\n" + "=" * 60)
    print("Step 6: Updating formulas...")
    print("=" * 60)

    # Update margin calculation to include a bonus
    engine.update_formulas(
        schema.id,
        row_formulas=[
            "margin = (amount - cost) * 1.1",  # 10% bonus
            "margin_pct = margin / amount",
            "unit_price = amount / quantity",
            "profit_score = margin * quantity",
        ],
    )

    result = engine.calculate(schema.id)
    print(f"Recalculation completed in {result.execution_time_ms:.2f}ms")

    # Get updated results
    print("\nUpdated margin values (with 10% bonus):")
    updated_df = engine.get_results(
        schema.id,
        columns=["id", "amount", "cost", "margin", "margin_pct"],
    )
    print(updated_df)

    # Step 7: View dependency graph
    print("\n" + "=" * 60)
    print("Step 7: Dependency graph...")
    print("=" * 60)

    graph = engine.get_dependency_graph(schema.id)
    print("\nNodes:")
    for node in graph["nodes"]:
        print(f"  {node['name']} ({node['type']})")

    print("\nEdges (dependencies):")
    for edge in graph["edges"]:
        print(f"  {edge['from']} -> {edge['to']}")

    # Step 8: Statistics
    print("\n" + "=" * 60)
    print("Step 8: Table statistics...")
    print("=" * 60)

    stats = engine.get_stats(schema.id)
    for key, value in stats.items():
        print(f"  {key}: {value}")

    print("\n" + "=" * 60)
    print("Example completed successfully!")
    print("=" * 60)


if __name__ == "__main__":
    main()
