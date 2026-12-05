-- Signal attributes of a static element or slice: v(0)'event, v(1)'event and v(1) = '1',
-- not v(3 downto 2)'stable, v(0)'last_value (LRM 16.2), and a clock idiom on an element
-- of a generate (the ClockMux case of Interpreter/vhdl_projects 86_ClockManager).
library ieee;
use ieee.std_logic_1164.all;

entity partattr is
end entity;

architecture sim of partattr is
  signal v      : std_logic_vector(3 downto 0) := "0000";
  signal n, m, k : integer := 0;
  signal lv     : std_logic := '0';
  signal clk_in : std_logic_vector(1 downto 0) := "00";
  signal q      : std_logic_vector(1 downto 0) := "00";
begin
  process
  begin
    wait on v until v(0)'event;
    n <= n + 1;
  end process;

  process (v)
  begin
    if v(1)'event and v(1) = '1' then
      m <= m + 1;
    end if;
    if not v(3 downto 2)'stable then
      k <= k + 1;
    end if;
    if v(0)'event then
      lv <= v(0)'last_value;
    end if;
  end process;

  g : for i in 0 to 1 generate
    p : process (clk_in(i))
    begin
      if clk_in(i)'event and clk_in(i) = '0' then
        q(i) <= not q(i);
      end if;
    end process;
  end generate;

  stim : process
  begin
    wait for 1 ns; v <= "0001"; clk_in <= "01";
    wait for 1 ns; v <= "0011"; clk_in <= "00";
    wait for 1 ns; v <= "0010"; clk_in <= "10";
    wait for 1 ns; v <= "1110"; clk_in <= "00";
    wait for 1 ns; v <= "0101"; clk_in <= "11";
    wait for 1 ns; clk_in <= "01";
    wait;
  end process;
end architecture;
