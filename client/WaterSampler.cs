using Crest;
using UnityEngine;

namespace SailwindMP;

public class WaterSampler
{
	private readonly SampleHeightHelper helper = new SampleHeightHelper();

	private float last = float.NaN;

	public float Height(Vector3 pos)
	{
		try
		{
			float height = OceanHeight.GetHeight(helper, pos);
			if (float.IsNaN(height) || float.IsInfinity(height))
			{
				return last;
			}
			if (height == 0f && !float.IsNaN(last))
			{
				return last;
			}
			last = height;
			return height;
		}
		catch
		{
			return last;
		}
	}
}
