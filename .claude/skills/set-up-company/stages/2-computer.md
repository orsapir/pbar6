# Stage 2: it works on this computer

This needs no server of the company. pbar6 brings small databases with made-up orders.

1. Run the tests in four terminals or one after the other. A quarter takes 2 to 5 minutes:

   ```powershell
   dotnet run --project tests\Pbar6.Tests -- --part 1/4
   ```

2. Start the made-up databases, and leave them running:

   ```powershell
   .\pbar playground
   ```

3. In another terminal:

   ```powershell
   .\pbar orders-details try
   ```

4. Show the person the pages. They see the idea at once:

   ```powershell
   .\pbar ui
   ```

| Problem | Reason |
| --- | --- |
| A test about Kafka, Oracle or logs fails after you chose another version of a package | This version does not fit. Try another one |
| Tests with killed processes fail only sometimes | The virus scanner holds the files. Run this part again alone, and tell the person |
| `pbar` is blocked | Programs may not start from the `TEMP` folder. Set `TEMP` to an allowed folder in this terminal |
| The computer has no SQLite | It is not a Windows computer. The message says what is missing |
