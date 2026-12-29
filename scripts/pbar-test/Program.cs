return await Reflow.From(EveryMinute())
    .DateField(minute => minute.StartsAt)
    .Update(Notes(), minute => new { minute.MinuteId, minute.StartsAt, Note = $"pbar wrote this for {minute.StartsAt:HH:mm}" })
    .Upsert()
    .Run(args);
