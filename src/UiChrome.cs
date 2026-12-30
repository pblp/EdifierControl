using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;

namespace EdifierControl
{
    internal static class UiChrome
    {
        static Style _sliderStyle;

        public static Style SliderStyle()
        {
            if (_sliderStyle != null) return _sliderStyle;
            _sliderStyle = (Style)XamlReader.Parse(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
       TargetType='Slider'>
  <Setter Property='Height' Value='28'/>
  <Setter Property='Width' Value='280'/>
  <Setter Property='IsMoveToPointEnabled' Value='True'/>
  <Setter Property='Focusable' Value='True'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='Slider'>
        <Grid Height='28'>
          <Track x:Name='PART_Track' VerticalAlignment='Center'>
            <Track.DecreaseRepeatButton>
              <RepeatButton Command='Slider.DecreaseLarge' Focusable='False' IsTabStop='False'>
                <RepeatButton.Template>
                  <ControlTemplate TargetType='RepeatButton'>
                    <Border Height='6' VerticalAlignment='Center' CornerRadius='2' Background='#5AA0DC'/>
                  </ControlTemplate>
                </RepeatButton.Template>
              </RepeatButton>
            </Track.DecreaseRepeatButton>
            <Track.Thumb>
              <Thumb Width='18' Height='22' Focusable='True'>
                <Thumb.Template>
                  <ControlTemplate TargetType='Thumb'>
                    <Border Background='#E6EAF2' BorderBrush='#5AA0DC' BorderThickness='1' CornerRadius='3'/>
                  </ControlTemplate>
                </Thumb.Template>
              </Thumb>
            </Track.Thumb>
            <Track.IncreaseRepeatButton>
              <RepeatButton Command='Slider.IncreaseLarge' Focusable='False' IsTabStop='False'>
                <RepeatButton.Template>
                  <ControlTemplate TargetType='RepeatButton'>
                    <Border Height='6' VerticalAlignment='Center' CornerRadius='2' Background='#464E60'/>
                  </ControlTemplate>
                </RepeatButton.Template>
              </RepeatButton>
            </Track.IncreaseRepeatButton>
          </Track>
        </Grid>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>");
            return _sliderStyle;
        }
    }
}
