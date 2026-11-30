-- v3.2.5 C7: dos instancias de entidades con paquetes de aritmetica distintos
-- (std_logic_signed y std_logic_unsigned): cada una compara y convierte sus
-- vectores con el signo de su propio paquete. GHDL: lt_s = '1' (-8 < 1), lt_u = '0' (8 > 1),
-- i_s = -8, i_u = 8.
library ieee;
use ieee.std_logic_1164.all;
use ieee.std_logic_signed.all;

entity cmp_signed is
  port (a, b : in std_logic_vector(3 downto 0); lt : out std_logic; s : out std_logic_vector(3 downto 0); i : out integer);
end entity;

architecture rtl of cmp_signed is
begin
  lt <= '1' when a < b else '0';
  s <= a + b;
  i <= conv_integer(a);
end architecture;

library ieee;
use ieee.std_logic_1164.all;
use ieee.std_logic_unsigned.all;

entity cmp_unsigned is
  port (a, b : in std_logic_vector(3 downto 0); lt : out std_logic; s : out std_logic_vector(3 downto 0); i : out integer);
end entity;

architecture rtl of cmp_unsigned is
begin
  lt <= '1' when a < b else '0';
  s <= a + b;
  i <= conv_integer(a);
end architecture;

library ieee;
use ieee.std_logic_1164.all;

entity mixed_arith is
end entity;

architecture tb of mixed_arith is
  signal a, b : std_logic_vector(3 downto 0) := "0000";
  signal lt_s, lt_u : std_logic;
  signal s_s, s_u : std_logic_vector(3 downto 0);
  signal i_s, i_u : integer;
begin
  us : entity work.cmp_signed port map (a => a, b => b, lt => lt_s, s => s_s, i => i_s);
  uu : entity work.cmp_unsigned port map (a => a, b => b, lt => lt_u, s => s_u, i => i_u);

  process
  begin
    a <= "1000"; b <= "0001";
    wait for 5 ns;
    a <= "0011"; b <= "1110";
    wait for 5 ns;
    wait;
  end process;
end architecture;
