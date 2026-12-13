-- Contraejemplo: contador libre de 8 bits sin carga, sin comparacion de fin de cuenta ni habilitacion de control; es solo un incrementador, asi que la regla de contador-controlador no debe aplicar.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity cc_free_running is
  port (
    clk   : in  std_logic;
    rst   : in  std_logic;
    count : out std_logic_vector(7 downto 0)
  );
end entity cc_free_running;

architecture rtl of cc_free_running is
  signal cnt : unsigned(7 downto 0) := (others => '0');
begin
  process (clk)
  begin
    if rising_edge(clk) then
      if rst = '1' then
        cnt <= (others => '0');
      else
        cnt <= cnt + 1;
      end if;
    end if;
  end process;

  count <= std_logic_vector(cnt);
end architecture rtl;
