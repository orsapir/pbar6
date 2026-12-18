return await Reflow.From(Index("orders"))
    .Ask(Api("risk").Post<RiskAnswer>("/risk/score"), document => document)
    .Ask(Api("delivery").Post<DeliveryAnswer>("/delivery/estimate"), document => document)
    .Update(Index("orders"), (document, risk, delivery) => new
    {
        RiskLevel = risk.Level,
        RiskScore = risk.Score,
        DeliveryDays = delivery.Days,
    })
    .Run(args);
