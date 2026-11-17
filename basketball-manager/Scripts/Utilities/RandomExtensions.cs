using System;

public static class RandomExtensions
{
	/// <summary>Normally distributed random number (Box-Muller transform).</summary>
	public static double NextGaussian(this Random random, double mean, double stdDev)
	{
		double u1 = 1.0 - random.NextDouble(); // avoid log(0)
		double u2 = random.NextDouble();
		double standardNormal = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
		return mean + stdDev * standardNormal;
	}
}
