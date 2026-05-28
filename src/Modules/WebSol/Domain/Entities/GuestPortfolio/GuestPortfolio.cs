using System;

namespace Domain.Entities.GuestPortfolio;

public class GuestPortfolio
{
	public string Portfolio { get; set; }
    public int IdPlayerOnline { get; set; }
    public int IdPlayerUnified { get; set; }

    public GuestPortfolio (string portfolio, int idPlayerOnline, int idPlayerUnified)
    {
        Portfolio = portfolio;
        IdPlayerOnline = idPlayerOnline;
        IdPlayerUnified = idPlayerUnified;
    }
}
