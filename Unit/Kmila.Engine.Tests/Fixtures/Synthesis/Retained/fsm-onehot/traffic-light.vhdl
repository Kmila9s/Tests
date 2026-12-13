-- Ejerce: FSM Moore con tipo enumerado de 6 estados (semaforo de dos vias) y temporizador integer por estado; yosys la recodifica a one-hot.
library ieee;
use ieee.std_logic_1164.all;

entity fo_traffic_light is
  port (
    clk     : in  std_logic;
    rst     : in  std_logic;
    tick    : in  std_logic;
    ns_lamp : out std_logic_vector(2 downto 0);  -- rojo, amarillo, verde
    ew_lamp : out std_logic_vector(2 downto 0)
  );
end entity fo_traffic_light;

architecture rtl of fo_traffic_light is
  type state_t is (NS_GREEN, NS_YELLOW, ALL_RED_1, EW_GREEN, EW_YELLOW, ALL_RED_2);
  signal state : state_t := ALL_RED_2;
  signal timer : integer range 0 to 15 := 0;
begin
  process (clk)
  begin
    if rising_edge(clk) then
      if rst = '1' then
        state <= ALL_RED_2;
        timer <= 0;
      elsif tick = '1' then
        if timer /= 0 then
          timer <= timer - 1;
        else
          case state is
            when NS_GREEN  => state <= NS_YELLOW; timer <= 3;
            when NS_YELLOW => state <= ALL_RED_1; timer <= 1;
            when ALL_RED_1 => state <= EW_GREEN;  timer <= 12;
            when EW_GREEN  => state <= EW_YELLOW; timer <= 3;
            when EW_YELLOW => state <= ALL_RED_2; timer <= 1;
            when ALL_RED_2 => state <= NS_GREEN;  timer <= 12;
          end case;
        end if;
      end if;
    end if;
  end process;

  process (all)
  begin
    ns_lamp <= "100";
    ew_lamp <= "100";
    case state is
      when NS_GREEN  => ns_lamp <= "001";
      when NS_YELLOW => ns_lamp <= "010";
      when EW_GREEN  => ew_lamp <= "001";
      when EW_YELLOW => ew_lamp <= "010";
      when others    => null;
    end case;
  end process;
end architecture rtl;
